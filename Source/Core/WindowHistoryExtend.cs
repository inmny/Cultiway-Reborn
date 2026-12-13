using System.Collections.Generic;

namespace Cultiway.Core;

public class WindowHistoryExtend
{
    internal System.Action<ScrollWindow> RestoreReading;
    public Dictionary<string, NanoObject> StoredObj = new();
}