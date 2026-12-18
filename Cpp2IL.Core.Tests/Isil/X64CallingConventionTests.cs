using System.Linq;
using Cpp2IL.Core.ISIL;

namespace Cpp2IL.Core.Tests.Isil;

public class X64CallingConventionTests
{
    [SetUp]
    public void Setup()
    {
        Cpp2IlApi.ResetInternalState();
        TestGameLoader.LoadSimple2019Game();
    }

    [Test]
    public void PeStackArgumentsStartAfterShadowSpace()
    {
        var appContext = Cpp2IlApi.CurrentAppContext!;
        var resolver = appContext.InstructionSet.CallingConventionResolver;

        Assert.That(resolver, Is.Not.Null, "expected a calling convention resolver for the test game");
        Assert.That(appContext.Binary is LibCpp2IL.PE.PE, Is.True, "test game binary must be PE for the MSVC shadow-space layout");

        // MSVC x64 reserves 0x20 bytes of shadow space above rsp at the call site, so the
        // first stack argument (slot 4) is at [rsp+0x20], the next at [rsp+0x28], and so on.
        // StackOffset operands from call resolution must use that rsp-relative layout so they
        // line up with the [rsp+disp] stores the compiler emitted before the call.
        var method = appContext.Assemblies
            .SelectMany(a => a.Types)
            .SelectMany(t => t.Methods)
            .FirstOrDefault(m => !m.IsStatic
                                 && m.Parameters.Count >= 5
                                 && !resolver!.ReturnsViaHiddenBuffer(m));

        Assert.That(method, Is.Not.Null, "expected to find an instance method with at least 5 parameters in the test game");

        var operands = resolver!.ResolveForManaged(method!);

        // operands: [this, p0, p1, p2, p3, p4, ..., MethodInfo]
        Assert.That(operands[4], Is.EqualTo(new StackOffset(0x20)), "first stack argument must sit at rsp+0x20 (after shadow space)");
        Assert.That(operands[5], Is.EqualTo(new StackOffset(0x28)), "second stack argument must sit at rsp+0x28");
    }
}
