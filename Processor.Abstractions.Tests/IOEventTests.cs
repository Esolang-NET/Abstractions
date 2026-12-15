namespace Esolang.Processor.Tests;

public class IOEventTests
{
    [Test]
    public async Task InputEvents_WriteInvokesCallback()
    {
        var capturedChar = ' ';
        var capturedInt = 0;
        string? capturedLine = null;
        string? capturedString = null;

        IOEvent.InputChar(c => capturedChar = c).Write('X');
        IOEvent.InputInt(i => capturedInt = i).Write(42);
        IOEvent.InputLine(s => capturedLine = s).Write("line");
        IOEvent.InputString(s => capturedString = s).Write("string");

        await Assert.That(capturedChar).IsEqualTo('X');
        await Assert.That(capturedInt).IsEqualTo(42);
        await Assert.That(capturedLine).IsEqualTo("line");
        await Assert.That(capturedString).IsEqualTo("string");
    }

    [Test]
    public async Task OutputEvents_ExposeOutput()
    {
        await Assert.That(IOEvent.OutputChar('A').Output).IsEqualTo('A');
        await Assert.That(IOEvent.OutputInt(123).Output).IsEqualTo(123);
        await Assert.That(IOEvent.OutputLine("line").Output).IsEqualTo("line");
        await Assert.That(IOEvent.OutputString("string").Output).IsEqualTo("string");
    }

    [Test]
    public async Task End_ExposesExitCode()
        => await Assert.That(IOEvent.End(42).ExitCode).IsEqualTo(42);

    [Test]
    public async Task Step_ExposesSteps()
    {
        await Assert.That(IOEvent.Step(1).Steps).IsEqualTo(1L);
        await Assert.That(new IOEvent.StepEvent(long.MaxValue).Steps).IsEqualTo(long.MaxValue);
    }

    [Test]
    [Arguments(0L)]
    [Arguments(-1L)]
    public async Task Step_NonPositiveSteps_Throws(long steps)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => IOEvent.Step(steps));
        await Assert.That(exception.ParamName).IsEqualTo("steps");
        await Assert.That(exception.ActualValue).IsEqualTo(steps);
    }
}
