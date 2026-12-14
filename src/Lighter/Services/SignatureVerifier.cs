using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Lighter.Services;

public readonly record struct SignatureState(bool Signed, bool Valid, string? Thumbprint, string? Subject)
{
    public static SignatureState Unsigned => new(false, false, null, null);
}

public static class SignatureVerifier
{
    private static readonly Guid WinTrustActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WtdUiNone = 2;
    private const uint WtdRevokeNone = 0;
    private const uint WtdChoiceFile = 1;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint Size;
        public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint WinVerifyTrust(
        IntPtr hwnd,
        [MarshalAs(UnmanagedType.LPStruct)] Guid actionId,
        IntPtr data);

    public static SignatureState Inspect(string path)
    {
        string? thumbprint;
        string? subject;

        try
        {
#pragma warning disable SYSLIB0057
            using var certificate = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
            thumbprint = certificate.GetCertHashString();
            subject = certificate.Subject;
        }
        catch
        {
            return SignatureState.Unsigned;
        }

        var valid = VerifyTrust(path) == 0;
        return new SignatureState(true, valid, thumbprint, subject);
    }

    public static bool IsUpdateSignatureAcceptable(SignatureState current, SignatureState update)
    {
        if (update.Signed && !update.Valid)
        {
            return false;
        }

        if (current.Signed && current.Valid)
        {
            return update.Signed
                && update.Valid
                && !string.IsNullOrEmpty(update.Thumbprint)
                && string.Equals(update.Thumbprint, current.Thumbprint, StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    private static uint VerifyTrust(string path)
    {
        var fileInfo = new WinTrustFileInfo
        {
            Size = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            FilePath = path
        };

        var filePointer = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        var dataPointer = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustData>());

        try
        {
            Marshal.StructureToPtr(fileInfo, filePointer, false);

            var data = new WinTrustData
            {
                Size = (uint)Marshal.SizeOf<WinTrustData>(),
                UiChoice = WtdUiNone,
                RevocationChecks = WtdRevokeNone,
                UnionChoice = WtdChoiceFile,
                File = filePointer,
                StateAction = WtdStateActionVerify
            };

            Marshal.StructureToPtr(data, dataPointer, false);
            var result = WinVerifyTrust(IntPtr.Zero, WinTrustActionGenericVerifyV2, dataPointer);

            var closeData = Marshal.PtrToStructure<WinTrustData>(dataPointer);
            closeData.StateAction = WtdStateActionClose;
            Marshal.StructureToPtr(closeData, dataPointer, false);
            WinVerifyTrust(IntPtr.Zero, WinTrustActionGenericVerifyV2, dataPointer);

            return result;
        }
        catch
        {
            return 1;
        }
        finally
        {
            Marshal.FreeHGlobal(filePointer);
            Marshal.FreeHGlobal(dataPointer);
        }
    }
}

