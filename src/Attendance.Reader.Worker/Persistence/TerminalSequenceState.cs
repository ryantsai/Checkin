namespace Attendance.Reader.Worker.Persistence;

/// <summary>Durable high-water mark for locally allocated terminal sequences.</summary>
public sealed class TerminalSequenceState
{
    public Guid TerminalId { get; set; }

    /// <summary>The next sequence to allocate. Sequences start at one.</summary>
    public long NextSequence { get; set; } = 1;
}
