using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Arsenal.Piano.Platform;

/// <summary>Windows-only launch and peer checks for the retained MIDI input owner.</summary>
public static class MidiHostProcess
{
    const uint CreateBreakawayFromJob = 0x01000000;
    const uint CreateNoWindow = 0x08000000;
    const uint CreateSuspended = 0x00000004;
    const uint CreateUnicodeEnvironment = 0x00000400;
    const uint StartfUseShowWindow = 0x00000001;
    const uint ProcessQueryLimitedInformation = 0x00001000;
    const uint TokenQuery = 0x00000008;
    const int TokenLogonSid = 28;
    const int ErrorInsufficientBuffer = 122;
    const uint SeGroupLogonId = 0xC0000000;

    /// <summary>
    /// Starts the exact executable under the current identity, without inheriting handles.
    /// Supports ArgumentList, WorkingDirectory and Environment; never invokes a shell.
    /// Checks complete job independence before resuming the child. A job that forbids
    /// breakaway causes an error, with no ordinary-launch fallback.
    /// </summary>
    public static void Start(ProcessStartInfo info)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        ArgumentNullException.ThrowIfNull(info);
        if (info.UseShellExecute || info.Arguments.Length != 0 || info.Verb.Length != 0 ||
            info.RedirectStandardInput || info.RedirectStandardOutput || info.RedirectStandardError ||
            info.UserName.Length != 0 || info.Domain.Length != 0 || info.Password != null ||
            info.PasswordInClearText != null || info.LoadUserProfile || info.ErrorDialog)
            throw new ArgumentException("MIDI helper launch requires the current identity, ArgumentList, and no shell or redirected handles.", nameof(info));

        CheckString(info.FileName, nameof(info.FileName));
        if (!Path.IsPathFullyQualified(info.FileName) || info.FileName.Contains('"'))
            throw new ArgumentException("MIDI helper executable must be an unquoted absolute path.", nameof(info));
        string executable = Path.GetFullPath(info.FileName);
        var commandLine = new StringBuilder();
        AppendArgument(commandLine, executable);
        foreach (string argument in info.ArgumentList)
        {
            CheckString(argument, nameof(info.ArgumentList));
            commandLine.Append(' ');
            AppendArgument(commandLine, argument);
        }
        if (commandLine.Length >= 32767)
            throw new ArgumentException("MIDI helper command line exceeds the Windows limit.", nameof(info));

        string? directory = null;
        if (info.WorkingDirectory.Length != 0)
        {
            CheckString(info.WorkingDirectory, nameof(info.WorkingDirectory));
            directory = Path.GetFullPath(info.WorkingDirectory);
        }

        // Preserve an explicitly configured environment as well as the ordinary inherited snapshot.
        var environment = new StringBuilder();
        foreach (var pair in info.Environment.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            CheckString(pair.Key, "environment variable name");
            bool driveDirectory = pair.Key.Length == 3 && pair.Key[0] == '=' &&
                char.IsAsciiLetter(pair.Key[1]) && pair.Key[2] == ':';
            if (pair.Key.Length == 0 || (pair.Key.Contains('=') && !driveDirectory))
                throw new ArgumentException("Invalid MIDI helper environment variable name.", nameof(info));
            if (pair.Value == null) continue;
            CheckString(pair.Value, "environment variable value");
            environment.Append(pair.Key).Append('=').Append(pair.Value).Append('\0');
        }
        environment.Append('\0'); // Marshal adds the second terminator even for an empty environment.
        var startup = new StartupInfo { Size = (uint)Marshal.SizeOf<StartupInfo>(), Flags = StartfUseShowWindow, ShowWindow = 0 };
        ProcessInformation process = default;
        bool created = false, resumed = false;
        nint environmentBlock = Marshal.StringToHGlobalUni(environment.ToString());
        try
        {
            // Explicit application name prevents executable-path ambiguity; the mutable command
            // line follows the Windows CRT argument rules, including empty args and trailing '\'.
            if (!CreateProcessW(executable, commandLine, 0, 0, false,
                    CreateBreakawayFromJob | CreateNoWindow | CreateUnicodeEnvironment | CreateSuspended,
                    environmentBlock, directory, ref startup, out process))
                throw NativeFailure("Unable to launch the MIDI helper with mandatory job breakaway");
            created = true;
            // Nested jobs can permit escape from an inner job but retain the child in an
            // outer job. No helper code may run until it is independent of the whole chain.
            if (!IsProcessInJob(process.Process, 0, out bool inJob))
                throw NativeFailure("Unable to verify MIDI helper job independence");
            if (inJob) throw new IOException("The MIDI helper remains in an enclosing Windows job; independent launch was refused.");
            uint previousCount = ResumeThread(process.Thread);
            if (previousCount == uint.MaxValue) throw NativeFailure("Unable to resume the independent MIDI helper");
            if (previousCount != 1) throw new IOException("The MIDI helper thread had an unexpected suspension state.");
            resumed = true;
        }
        catch (Exception failure)
        {
            if (created && !resumed && !TerminateProcess(process.Process, 1))
                throw new AggregateException("MIDI helper launch failed and its suspended process could not be terminated.",
                    failure, NativeFailure("Unable to terminate the rejected MIDI helper"));
            throw;
        }
        finally
        {
            if (process.Thread != 0) CloseHandle(process.Thread);
            if (process.Process != 0) CloseHandle(process.Process);
            Marshal.FreeHGlobal(environmentBlock);
        }
    }

    /// <summary>
    /// Returns the connected pipe's OS server PID after verifying its token's logon SID.
    /// The caller must also use PipeOptions.CurrentUserOnly for account/elevation enforcement
    /// and compare this PID with the protocol hello. This does not attest an executable or signer.
    /// </summary>
    public static int VerifyServer(NamedPipeClientStream pipe)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        ArgumentNullException.ThrowIfNull(pipe);
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid))
            throw NativeFailure("Unable to identify the MIDI helper pipe server");
        if (pid == 0 || pid > int.MaxValue)
            throw new IOException("The MIDI helper pipe returned an invalid process ID.");

        using SafeProcessHandle process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (process.IsInvalid) throw NativeFailure("Unable to inspect the MIDI helper process");
        if (!OpenProcessToken(process, TokenQuery, out SafeAccessTokenHandle token))
        {
            var failure = NativeFailure("Unable to inspect the MIDI helper process token");
            token?.Dispose();
            throw failure;
        }
        using (token)
        {
            if (!string.Equals(ReadLogonSid(token), MidiHostEndpoint.LogonSid(), StringComparison.Ordinal))
                throw new UnauthorizedAccessException("The MIDI helper belongs to a different Windows logon session.");
        }
        // Keep the process handle alive while rechecking the connection's kernel-reported identity.
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint confirmed))
            throw NativeFailure("Unable to recheck the MIDI helper pipe server");
        if (confirmed != pid) throw new IOException("The MIDI helper pipe server changed during verification.");
        return (int)pid;
    }

    internal static string CurrentProcessLogonSid()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out SafeAccessTokenHandle token))
        {
            var failure = NativeFailure("Unable to inspect the current process token");
            token?.Dispose();
            throw failure;
        }
        using (token) return ReadLogonSid(token);
    }

    internal static string ImpersonatedLogonSid()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        // OpenAsSelf permits querying a SecurityIdentification token. It changes the
        // access check, not which token is opened. Never fall back to the process token.
        if (!OpenThreadToken(GetCurrentThread(), TokenQuery, true, out SafeAccessTokenHandle token))
        {
            var failure = NativeFailure("Unable to inspect the impersonated MIDI client token");
            token?.Dispose();
            throw failure;
        }
        using (token) return ReadLogonSid(token);
    }

    internal static string ReadLogonSid(SafeAccessTokenHandle token)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        ArgumentNullException.ThrowIfNull(token);
        // WindowsIdentity.Groups intentionally filters SE_GROUP_LOGON_ID out. Query
        // the native TokenLogonSid class, whose result is a TOKEN_GROUPS with one SID.
        bool probe = GetTokenInformation(token, TokenLogonSid, 0, 0, out uint required);
        int error = Marshal.GetLastWin32Error();
        if (probe || error != ErrorInsufficientBuffer)
            throw new IOException($"Unable to query the Windows logon SID (Win32 {error}).", new Win32Exception(error));
        uint headerSize = (uint)Marshal.SizeOf<TokenGroupsOne>();
        if (required < headerSize || required > 4096)
            throw new IOException("Windows returned missing or oversized logon SID information.");
        nint buffer = Marshal.AllocHGlobal((int)required);
        try
        {
            if (!GetTokenInformation(token, TokenLogonSid, buffer, required, out uint written))
                throw NativeFailure("Unable to read the Windows logon SID");
            if (written < headerSize || written > required)
                throw new IOException("Windows returned an invalid logon SID buffer length.");
            var groups = Marshal.PtrToStructure<TokenGroupsOne>(buffer);
            if (groups.Count != 1 || (groups.Group.Attributes & SeGroupLogonId) != SeGroupLogonId)
                throw new IOException("The Windows token does not contain exactly one logon SID.");
            long sidOffset = groups.Group.Sid.ToInt64() - buffer.ToInt64();
            if (sidOffset < headerSize || sidOffset > written - 8)
                throw new IOException("Windows returned a logon SID outside its information buffer.");
            if (!IsValidSid(groups.Group.Sid)) throw new IOException("Windows returned an invalid logon SID.");
            uint sidLength = GetLengthSid(groups.Group.Sid);
            if (sidLength < 8 || sidLength > written - sidOffset)
                throw new IOException("Windows returned a truncated logon SID.");
            return new SecurityIdentifier(groups.Group.Sid).Value;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    static void CheckString(string value, string name)
    {
        ArgumentNullException.ThrowIfNull(value, name);
        if (value.Contains('\0')) throw new ArgumentException("Embedded NUL characters are not permitted.", name);
    }

    static void AppendArgument(StringBuilder target, string value)
    {
        target.Append('"');
        int slashes = 0;
        foreach (char character in value)
        {
            if (character == '\\') { slashes++; continue; }
            if (character == '"') target.Append('\\', slashes * 2 + 1);
            else target.Append('\\', slashes);
            target.Append(character);
            slashes = 0;
        }
        target.Append('\\', slashes * 2).Append('"');
    }

    static IOException NativeFailure(string operation)
    {
        int error = Marshal.GetLastWin32Error();
        return new IOException($"{operation} (Win32 {error}).", new Win32Exception(error));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfo
    {
        public uint Size;
        public nint Reserved, Desktop, Title;
        public uint X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public ushort ShowWindow, ReservedSize;
        public nint ReservedData, StandardInput, StandardOutput, StandardError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInformation
    {
        public nint Process, Thread;
        public uint ProcessId, ThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SidAndAttributes
    {
        public nint Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct TokenGroupsOne
    {
        public uint Count;
        public SidAndAttributes Group;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CreateProcessW(string applicationName, StringBuilder commandLine,
        nint processAttributes, nint threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags, nint environment, string? currentDirectory,
        ref StartupInfo startupInfo, out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool IsProcessInJob(nint process, nint job, [MarshalAs(UnmanagedType.Bool)] out bool result);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint ResumeThread(nint thread);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool TerminateProcess(nint process, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OpenProcessToken(SafeProcessHandle process, uint desiredAccess, out SafeAccessTokenHandle token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OpenProcessToken(nint process, uint desiredAccess, out SafeAccessTokenHandle token);

    [DllImport("kernel32.dll")]
    static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll")]
    static extern nint GetCurrentThread();

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool OpenThreadToken(nint thread, uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool openAsSelf,
        out SafeAccessTokenHandle token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetTokenInformation(SafeAccessTokenHandle token, int informationClass,
        nint information, uint informationLength, out uint returnLength);

    [DllImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool IsValidSid(nint sid);

    [DllImport("advapi32.dll")]
    static extern uint GetLengthSid(nint sid);
}
