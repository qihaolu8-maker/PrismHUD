# Use the real visible-price decoder and the existing synthetic shop scene.
# Extend only the SDK stubs in memory, never rewrite or patch production code.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$paths=@('DeckAnalysis','RelicLens','OfferReview','OfferReader','MarketPlan','Basket','BasketReader' |
    ForEach-Object {"$root/src/$_.cs"})+"$root/qa/modcenter/offers/Scene.cs"+"$PSScriptRoot/Fixture.cs"+"$PSScriptRoot/Cases.cs"
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@(
    foreach($path in $paths){
        $source=[IO.File]::ReadAllText($path)
        $name=[IO.Path]::GetFileName($path)
        if($name -eq 'Scene.cs'){
            $source=$source -replace 'class (Run|Player|RelicModel|PotionModel|NMerchantInventory|CanvasItem)\b','partial class $1'
            $source=$source.Replace('NMerchantInventory Inventory=>this','NMerchantInventory Inventory=>Replacement??this')
        }
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source,$null,$name)
    }
)
$references=[Microsoft.CodeAnalysis.MetadataReference[]]@(Get-ChildItem "$PSHOME/ref" -Filter '*.dll' |
    ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_.FullName)})
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$unit=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('BasketStockChecks',$trees,$references,$options)
$output=[IO.MemoryStream]::new()
try{
    $result=$unit.Emit($output)
    if(!$result.Success){$result.Diagnostics|Where-Object Severity -eq Error|ForEach-Object ToString;throw 'Stock fixture did not compile'}
    $probe=[Reflection.Assembly]::Load($output.ToArray()).GetType('PrismHUD.StockCases')
    "Visible basket stock: $($probe.GetMethod('Run').Invoke($null,$null)) assertions passed"
}finally{$output.Dispose()}
