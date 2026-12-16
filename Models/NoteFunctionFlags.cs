namespace Zylafaun.Models
{
    /// <summary>
    /// 64-bit word of note-function flags carried by every <see cref="ZyNote"/>
    /// (<see cref="ZyNote.FunctionFlags"/>). Each bit is a distinct on/off marker
    /// describing a function the note serves.
    ///
    /// No bits are assigned yet. Bit meanings are added here only when the user
    /// rules them — never invented by a session. Unrecognized bits must be
    /// preserved on load, not cleared.
    /// </summary>
    [Flags]
    public enum NoteFunctionFlags : ulong
    {
        None = 0UL,
    }
}
