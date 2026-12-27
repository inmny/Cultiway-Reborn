namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>可移动空间的唯一对外接口。途中撤下实际入口，保留出发港用于返航。货物只记已经离仓的数量。</summary>
internal sealed class MovingPort
{
    public long Owner, Origin, Destination, Revision;
    public float X, Y, Height, Tilt;
    public int Fuel, Hull = 100, Trips, Emergencies;
    public int Left, Right;
    public string Goods;
    public double Next, Duty;
    public bool Returning, Unloading;
    // 只在渲染时使用的前一拍，读档直接显示最新位置。
    [Newtonsoft.Json.JsonIgnore] internal double At = -1;
    [Newtonsoft.Json.JsonIgnore] internal float FromX, FromY, FromHeight;
    internal bool Moving => Destination != 0;
    internal MovingPort Copy() => (MovingPort)MemberwiseClone();
}
