using System.IO;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class SignatureVerifierTests
{
    private static SignatureState Signed(string thumbprint, bool valid = true)
        => new(true, valid, thumbprint, "CN=Test");

    [Fact]
    public void InspectDetectsSignedSystemBinary()
    {
        var path = Path.Combine(Environment.SystemDirectory, "kernel32.dll");
        var state = SignatureVerifier.Inspect(path);

        Assert.True(state.Signed, "kernel32.dll should be signed");
        Assert.True(state.Valid, "kernel32.dll signature should validate");
        Assert.False(string.IsNullOrWhiteSpace(state.Thumbprint));
    }

    [Fact]
    public void InspectReportsUnsignedAssembly()
    {
        var state = SignatureVerifier.Inspect(typeof(SignatureVerifier).Assembly.Location);
        Assert.False(state.Signed);
        Assert.False(state.Valid);
    }

    [Fact]
    public void UnsignedToUnsignedIsAccepted()
    {
        Assert.True(SignatureVerifier.IsUpdateSignatureAcceptable(
            SignatureState.Unsigned,
            SignatureState.Unsigned));
    }

    [Fact]
    public void UnsignedCanMoveToSignedUpdate()
    {
        Assert.True(SignatureVerifier.IsUpdateSignatureAcceptable(
            SignatureState.Unsigned,
            Signed("AAA")));
    }

    [Fact]
    public void SignedBuildRejectsUnsignedUpdate()
    {
        Assert.False(SignatureVerifier.IsUpdateSignatureAcceptable(
            Signed("AAA"),
            SignatureState.Unsigned));
    }

    [Fact]
    public void SignedBuildAcceptsSamePublisher()
    {
        Assert.True(SignatureVerifier.IsUpdateSignatureAcceptable(
            Signed("AAA"),
            Signed("aaa")));
    }

    [Fact]
    public void SignedBuildRejectsDifferentPublisher()
    {
        Assert.False(SignatureVerifier.IsUpdateSignatureAcceptable(
            Signed("AAA"),
            Signed("BBB")));
    }

    [Fact]
    public void InvalidSignedUpdateIsRejected()
    {
        Assert.False(SignatureVerifier.IsUpdateSignatureAcceptable(
            SignatureState.Unsigned,
            Signed("AAA", valid: false)));
    }

    [Fact]
    public void InvalidCurrentSignatureBehavesLikeUnsigned()
    {
        Assert.True(SignatureVerifier.IsUpdateSignatureAcceptable(
            Signed("AAA", valid: false),
            SignatureState.Unsigned));
    }
}



