namespace Esolang.Processor;

/// <summary>
/// Identifies the language a state token was issued for. The value is
/// stored as the language tag byte in the state token envelope
/// (<c>StateTokenFormat</c>, available on net10.0 and later), so existing
/// values must never change or be reused: a token issued by one
/// language's processor must keep decoding as that language's token
/// (and be rejected as a language mismatch by the others).
/// </summary>
public enum StateTokenLanguage : byte
{
    /// <summary>Brainfuck (<c>Esolang.Brainfuck.Processor</c>).</summary>
    Brainfuck = 1,

    /// <summary>Piet (<c>Esolang.Piet.Processor</c>).</summary>
    Piet = 2,

    /// <summary>Funge-98 (<c>Esolang.Funge.Processor</c>).</summary>
    Funge = 3,

    /// <summary>Whitespace (<c>Esolang.Whitespace.Processor</c>).</summary>
    Whitespace = 4,
}
