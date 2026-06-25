namespace Spirit;

/// <summary>
/// Wire protocol: newline-delimited ASCII frames over TCP.
/// Deliberately not binary — easier to debug with netcat/telnet during dev,
/// and the event rate (touch input) is way below where framing overhead matters.
///
/// Frame format: "OPCODE arg1 arg2\n"
///
/// MOVE dx dy          - relative cursor delta (floats, pre-scaled on phone side)
/// CLICK_L              - left click (down+up)
/// CLICK_R               - right click (down+up)
/// DRAG_START           - mouse-down, held
/// DRAG_MOVE dx dy      - move while button held
/// DRAG_END             - mouse-up
/// SCROLL dy            - vertical scroll (positive = up, matches wheel delta convention)
/// HSCROLL dx           - horizontal scroll (positive = right)
/// ZOOM delta            - maps to Ctrl+Wheel; delta sign matches SCROLL
/// PING                  - keepalive, server just consumes it
/// </summary>
public enum OpCode
{
    Move,
    ClickLeft,
    ClickRight,
    DragStart,
    DragMove,
    DragEnd,
    Scroll,
    HScroll,
    Zoom,
    Ping,
    Unknown
}

public readonly record struct InputEvent(OpCode Op, float Arg1 = 0f, float Arg2 = 0f)
{
    /// <summary>
    /// Parses a single line (already stripped of the trailing \n) into an InputEvent.
    /// Returns Unknown on any malformed input rather than throwing — a single garbled
    /// frame (e.g. from a flaky WiFi connection) should never kill the server loop.
    /// </summary>
    public static InputEvent Parse(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return new InputEvent(OpCode.Unknown);

        var op = parts[0] switch
        {
            "MOVE" => OpCode.Move,
            "CLICK_L" => OpCode.ClickLeft,
            "CLICK_R" => OpCode.ClickRight,
            "DRAG_START" => OpCode.DragStart,
            "DRAG_MOVE" => OpCode.DragMove,
            "DRAG_END" => OpCode.DragEnd,
            "SCROLL" => OpCode.Scroll,
            "HSCROLL" => OpCode.HScroll,
            "ZOOM" => OpCode.Zoom,
            "PING" => OpCode.Ping,
            _ => OpCode.Unknown
        };

        float a1 = 0f, a2 = 0f;
        if (parts.Length > 1) float.TryParse(parts[1], out a1);
        if (parts.Length > 2) float.TryParse(parts[2], out a2);

        return new InputEvent(op, a1, a2);
    }
}
