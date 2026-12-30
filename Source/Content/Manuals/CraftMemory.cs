namespace Cultiway.Content;

/// <summary>随本人手记走的炉印。回验过三件才能自立一家，亲授与旁学分别记录。</summary>
public sealed class CraftMemory
{
    /// <summary>首创者和实际传授人。</summary>
    public long Seal, Teacher;
    /// <summary>本人经手且通过回验的次数。</summary>
    public int Proven;
    /// <summary>未得许可的旁学。</summary>
    public bool Copied;
    /// <summary>入册时手记不得共用。</summary>
    internal CraftMemory Copy() => (CraftMemory)MemberwiseClone();
}
