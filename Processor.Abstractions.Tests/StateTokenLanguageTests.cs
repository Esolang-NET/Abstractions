namespace Esolang.Processor.Tests;

// Runs on every test target, including net48 against the
// netstandard2.0 build: the language tag values are part of the
// wire format and must never change.
public class StateTokenLanguageTests
{
    [Test]
    public async Task LanguageTags_AreStable()
    {
        var brainfuck = (byte)StateTokenLanguage.Brainfuck;
        var piet = (byte)StateTokenLanguage.Piet;
        var funge = (byte)StateTokenLanguage.Funge;
        var whitespace = (byte)StateTokenLanguage.Whitespace;
        await Assert.That(brainfuck).IsEqualTo((byte)1);
        await Assert.That(piet).IsEqualTo((byte)2);
        await Assert.That(funge).IsEqualTo((byte)3);
        await Assert.That(whitespace).IsEqualTo((byte)4);
    }
}
