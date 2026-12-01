using System;
using System.Runtime.InteropServices;

// Windows Credential Manager encrypts the refresh token for the signed-in OS user.
internal static class GoogleLoginVault
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private const string Target = "NutNut/GoogleDrive";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint flags, type;
        public string target, comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME written;
        public uint blobSize;
        public IntPtr blob;
        public uint persist, attributes;
        public IntPtr attributeList;
        public string alias, user;
    }
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr result);
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWriteW(ref Credential credential, uint flags);
    [DllImport("advapi32", CharSet = CharSet.Unicode)]
    private static extern bool CredDeleteW(string target, uint type, uint flags);
    [DllImport("advapi32")] private static extern void CredFree(IntPtr ptr);
#endif
    internal static string Read(string profile)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (CredReadW(Target, 1, 0, out var ptr))
        {
            try {
                var value = Marshal.PtrToStructure<Credential>(ptr);
                if (value.user == profile) return Marshal.PtrToStringUni(value.blob, (int)value.blobSize / 2);
            } finally { CredFree(ptr); }
        }
#endif
        return null;
    }

    internal static void Store(string profile, string token)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (string.IsNullOrEmpty(token)) return;
        var ptr = Marshal.StringToCoTaskMemUni(token);
        try {
            var credential = new Credential { type = 1, target = Target, persist = 2, user = profile,
                blob = ptr, blobSize = (uint)(token.Length * 2) };
            CredWriteW(ref credential, 0);
        } finally { Marshal.ZeroFreeCoTaskMemUnicode(ptr); }
#endif
    }

    internal static void Clear()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        CredDeleteW(Target, 1, 0);
#endif
    }
}
