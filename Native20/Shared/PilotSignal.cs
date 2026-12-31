namespace PrismHUD;

internal enum PilotLight { Ready, Driving, Thinking, Waiting, Intervention }

internal readonly record struct PilotSignal(PilotLight Light,string Text)
{
    internal string Color=>Light switch{
        PilotLight.Driving=>"6EF4A8",PilotLight.Thinking=>"70C1FF",PilotLight.Waiting=>"FFD477",
        PilotLight.Intervention=>"FF827B",_=>"95AEBF"
    };
    internal static PilotSignal Read(bool driving,bool pending,bool waiting,bool manual,bool ask,bool fault)
    {
        if(fault||ask||manual)return new(PilotLight.Intervention,ask?"请确认":fault?"保护暂停":"请手选");
        if(waiting)return new(PilotLight.Waiting,"等待界面");
        if(pending)return new(PilotLight.Thinking,"计算中");
        return driving?new(PilotLight.Driving,"接管中"):new(PilotLight.Ready,"仅建议");
    }
}
