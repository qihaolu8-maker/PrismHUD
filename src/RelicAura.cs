using System;
using Godot;

namespace PrismHUD;

// A small, white, OUTSIDE-only alpha mask for the current relic. The source
// texture belongs to the game. Only the temporary glow texture is ours.
internal sealed partial class RelicAura:IDisposable
{
    // AtlasTexture.GetImage tries to blit a region before the compressed
    // source can be unpacked. Open the sheet first and crop in RGBA8.
    // Retain at most one decoded page, only for this target's bake.
    sealed class Sheet:IDisposable
    {
        Texture2D parent;
        Image pixels;
        public void Dispose(){pixels?.Dispose();pixels=null;parent=null;}
        internal Image Read(Texture2D tex)
        {
            if(tex is not AtlasTexture slice)return tex.GetImage();
            var atlas=slice.Atlas;
            if(!GodotObject.IsInstanceValid(atlas) || atlas is AtlasTexture ||
               (long)atlas.GetWidth()*atlas.GetHeight()>4096L*4096)return null;
            if(!ReferenceEquals(parent,atlas)){
                Dispose();parent=atlas;pixels=atlas.GetImage();
                if(pixels==null || pixels.IsEmpty() ||
                   (pixels.IsCompressed() && pixels.Decompress()!=Error.Ok)){Dispose();return null;}
                pixels.Convert(Image.Format.Rgba8);
            }
            var pos=(Vector2I)slice.Region.Position.Round();
            var size=(Vector2I)slice.Region.Size.Round();
            if(size.X==0)size.X=pixels.GetWidth();
            if(size.Y==0)size.Y=pixels.GetHeight();
            var offset=(Vector2I)slice.Margin.Position.Round();
            if(pos.X<0 || pos.Y<0 || size.X<=0 || size.Y<=0 || offset.X<0 || offset.Y<0 ||
               pos.X+size.X>pixels.GetWidth() || pos.Y+size.Y>pixels.GetHeight() ||
               offset.X+size.X>tex.GetWidth() || offset.Y+size.Y>tex.GetHeight())return null;
            var output=Image.CreateEmpty(tex.GetWidth(),tex.GetHeight(),false,Image.Format.Rgba8);
            output.BlitRect(pixels,new Rect2I(pos,size),offset);
            return output;
        }
    }
    // The first layer is shared with the classic single-icon renderer. We
    // retain only opacity, and never mutate or store the game's artwork.
    sealed class Alpha
    {
        Texture2D key;
        internal byte[] Data;
        internal int W,H;
        internal void Clear(){key=null;Data=null;}
        internal bool Read(Texture2D tex,int limit,Sheet sheet)
        {
            if(ReferenceEquals(tex,key))return Data!=null;
            key=tex;Data=null;
            if(tex.GetWidth() is <=0 or >2048 || tex.GetHeight() is <=0 or >2048)return false;
            using var img=sheet.Read(tex);
            if(img==null || img.IsEmpty() || (img.IsCompressed() && img.Decompress()!=Error.Ok))return false;
            img.Convert(Image.Format.Rgba8);
            float scale=Math.Min(1,limit/(float)Math.Max(img.GetWidth(),img.GetHeight()));
            W=(int)MathF.Round(img.GetWidth()*scale);H=(int)MathF.Round(img.GetHeight()*scale);
            if(W<2 || H<2)return false;
            if(scale<1)img.Resize(W,H,Image.Interpolation.Bilinear);
            var rgba=img.GetData();
            Data=new byte[W*H];
            for(int i=0;i<Data.Length;i++)Data[i]=rgba[i*4+3];
            return true;
        }
    }
    readonly Alpha primary=new();
    Texture2D source;
    ImageTexture mask;
    int width,height,pad;
    public void Dispose()
    {
        ClearContour();primary.Clear();
        source=null;
        mask?.Dispose();
        mask=null;
    }

    internal bool Draw(Control layer,Texture2D icon,Rect2 bounds,Color color)
    {
        if(!GodotObject.IsInstanceValid(icon))return false;
        if(!ReferenceEquals(source,icon))
        {
            mask?.Dispose();mask=null;
            source=icon;
            // Never read pixels again during the pulse or a hover/zoom tween.
            if(icon.GetWidth() is <=0 or >1024 || icon.GetHeight() is <=0 or >1024)return false;
            using var sheet=new Sheet();
            if(!primary.Read(icon,192,sheet))return false;
            width=primary.W;height=primary.H;
            if(width<8||height<8)return false;
            pad=Math.Max(4,(int)MathF.Ceiling(Math.Min(width,height)*.105f));
            byte[] aura=Build(primary.Data,width,height,pad,alphaOnly:true);
            if(aura==null)return false;
            using var white=Image.CreateFromData(width+pad*2,height+pad*2,false,Image.Format.Rgba8,aura);
            mask=ImageTexture.CreateFromImage(white);
        }
        if(mask==null)return false;
        float dx=bounds.Size.X*pad/width,dy=bounds.Size.Y*pad/height;
        layer.DrawTextureRect(mask,bounds.GrowIndividual(dx,dy,dx,dy),false,color);
        return true;
    }

    // Chamfer distance, bounded by the raster budgets of the two renderers.
    internal static byte[] Build(byte[] rgba,int w,int h,int pad,bool alphaOnly=false,bool exterior=false)
    {
        int stride=w+2*pad,rows=h+2*pad,n=stride*rows;
        var dist=new int[n];Array.Fill(dist,4096);
        int solid=0;
        for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                if(rgba[alphaOnly?y*w+x:4*(y*w+x)+3]>=104){
                    dist[(y+pad)*stride+x+pad]=0;solid++;
                }
        if(solid==0 || (exterior?solid==w*h:solid>=w*h*.96f))return null;
        if(exterior){
            // Only flood from the outside. Holes in a handle, a card's
            // portrait window and letters must not get their own outlines.
            var queue=new int[n];int head=0,tail=0;
            void Visit(int i){
                if(dist[i]!=4096)return;
                dist[i]=-1;queue[tail++]=i;
            }
            Visit(0);
            while(head<tail){
                int i=queue[head++];
                if(i%stride!=0)Visit(i-1);
                if(i%stride!=stride-1)Visit(i+1);
                if(i>=stride)Visit(i-stride);
                if(i<n-stride)Visit(i+stride);
            }
            for(int i=0;i<n;i++)dist[i]=dist[i]<0?4096:0;
        }
        for(int pass=0;pass<2;pass++){
            int step=pass==0?1:-1,up=stride*step;
            for(int y=1;y<rows-1;y++){
                int i=pass==0?y*stride+1:(rows-1-y)*stride+stride-2;
                for(int x=1;x<stride-1;x++,i+=step){
                    if(dist[i]==0)continue;
                    int side=Math.Min(dist[i-up],dist[i-step])+3;
                    int diagonal=Math.Min(dist[i-up-step],dist[i-up+step])+4;
                    dist[i]=Math.Min(dist[i],Math.Min(side,diagonal));
                }
            }
        }
        var pixels=new byte[n*4];
        for(int i=0;i<n;i++){
            float d=dist[i]/(3f*pad);
            // A hairline of light and a much softer bloom; no fill on the art.
            float a=d<=0||d>=1?0:d<=.19f?1f:.58f*(1-d)*(1-d);
            if(exterior && d<1){
                if(d>0)a=Math.Min(1,.88f*(1-d)*(1-d)+.73f*Math.Max(0,1-d*4));
                int x=i%stride-pad,y=i/stride-pad;
                if((uint)x<w && (uint)y<h){
                    int k=y*w+x;
                    int coverage=rgba[alphaOnly?k:4*k+3];
                    if(d==0 && (dist[i-1]>0 || dist[i+1]>0 || dist[i-stride]>0 || dist[i+stride]>0))
                        a=1;
                    a*=1-coverage/255f;
                }
            }
            pixels[4*i]=pixels[4*i+1]=pixels[4*i+2]=255;
            pixels[4*i+3]=(byte)MathF.Round(255*a);
        }
        return pixels;
    }
}
