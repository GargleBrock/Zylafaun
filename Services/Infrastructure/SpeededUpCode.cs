using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace Zylafaun.Services.Infrastructure
{
    /// <summary>
    /// Ruling D600 (2026-12-24, his "Put that on a switch in the inspector"): speeded-up code,
    /// on or off by <c>SharedSettings.SpeededUpCode</c>, set in the Inspector.
    /// <para>A development build (Debug) carries a mark in its program file, the assembly's
    /// <see cref="DebuggableAttribute"/>, that forbids .NET to optimize the machine code it
    /// makes at run time. That one bit is nearly the whole difference in speed between a
    /// development build and an optimized one; the compiled program is otherwise the same,
    /// and no second build is needed. The mark is read when the program file is loaded, so a
    /// change of it takes effect at the next start.</para>
    /// <para><see cref="StartAgainIfNeeded"/> runs at the very start of the program: where the
    /// program file does not agree with the setting (the setting was changed, or the program
    /// was built again, which always gives the ordinary file), it writes the file with the
    /// mark set as wanted and starts the program once more.</para>
    /// <para>The file written keeps the time of its build plus one millisecond, on purpose. The time
    /// still says when the program was built, and because it is not the same time, the next build
    /// replaces the file with the ordinary one, so tests are never run on speeded-up code without
    /// being told.</para>
    /// </summary>
    public static class SpeededUpCode
    {
        /// <summary>
        /// The environment variable that decides instead of the setting: <c>1</c> on, <c>0</c>
        /// off. It is how the switch is checked here without touching his settings.
        /// </summary>
        public const string DecidingVariable = "ZYLAFAUN_SPEEDED_UP_CODE";

        /// <summary>Set for the copy that is started again, so it never starts a third.</summary>
        private const string StartedAgainVariable = "ZYLAFAUN_STARTED_AGAIN";

        /// <summary>
        /// Whether there is anything to switch: a released build is always optimized.
        /// </summary>
        public static bool CanBeSwitched
        {
            get
            {
#if DEBUG
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Whether the running copy's code is speeded up.</summary>
        public static bool InUse =>
            typeof(SpeededUpCode).Assembly.GetCustomAttribute<DebuggableAttribute>()
                is not { IsJITOptimizerDisabled: true };

        /// <summary>
        /// Makes the running copy agree with the setting. True when the program was started
        /// again and this copy is to end. A failure is logged and the program goes on with the
        /// code it has. Not done under a debugger, which would lose the program, nor in a test
        /// copy (D417) unless <see cref="DecidingVariable"/> asks for it, because the session
        /// that started a test copy closes it by its process number.
        /// </summary>
        public static bool StartAgainIfNeeded(
            Func<bool> setting, bool isTestCopy, string[] arguments, Action<string> log)
        {
            if (!CanBeSwitched) return false;
            try
            {
                string programFile = typeof(SpeededUpCode).Assembly.Location;
                RemoveFormerFiles(programFile);

                string? decided = Environment.GetEnvironmentVariable(DecidingVariable);
                bool wanted = decided switch { "1" => true, "0" => false, _ => setting() };
                log($"Speeded-up code: {(InUse ? "in use" : "not in use")}; wanted: {(wanted ? "yes" : "no")}.");
                if (InUse == wanted || Debugger.IsAttached) return false;
                if (isTestCopy && decided is not ("1" or "0")) return false;

                if (Environment.GetEnvironmentVariable(StartedAgainVariable) == "1")
                {
                    log("Speeded-up code: the program was already started again once; it goes on as it is.");
                    return false;
                }

                // Started as "dotnet Zylafaun.dll", the process is not the program's own.
                if (Environment.ProcessPath is not { } program
                    || !string.Equals(Path.GetFileNameWithoutExtension(program),
                        Path.GetFileNameWithoutExtension(programFile), StringComparison.OrdinalIgnoreCase))
                    return false;

                if (IsSpeededUp(programFile) != wanted) Write(programFile, wanted);

                var start = new ProcessStartInfo(program)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Environment.CurrentDirectory,
                };
                foreach (string argument in arguments) start.ArgumentList.Add(argument);
                start.Environment[StartedAgainVariable] = "1";
                using var next = Process.Start(start);
                if (next is null) return false;
                // This copy may have been given the front of the screen; it passes it on.
                AllowSetForegroundWindow(next.Id);
                log($"Speeded-up code: the program file was set {(wanted ? "to speeded-up" : "back to ordinary")} code; "
                    + $"started again as process {next.Id}, and this copy ends.");
                return true;
            }
            catch (Exception ex)
            {
                log("Speeded-up code: could not be set, the program goes on as it is: " + ex);
                return false;
            }
        }

        /// <summary>Whether the program file at <paramref name="programFile"/> is speeded up.</summary>
        public static bool IsSpeededUp(string programFile)
        {
            byte[] file = File.ReadAllBytes(programFile);
            return (Flags(file, FlagsPosition(file)) & DebuggableAttribute.DebuggingModes.DisableOptimizations) == 0;
        }

        /// <summary>
        /// Writes the program file with the mark set as wanted. Works while the program runs:
        /// a loaded file cannot be overwritten but can be renamed, so the former file is moved
        /// aside and removed at a later start.
        /// </summary>
        public static void Write(string programFile, bool speededUp)
        {
            byte[] file = File.ReadAllBytes(programFile);
            int position = FlagsPosition(file);
            var flags = Flags(file, position);
            flags = speededUp
                ? flags & ~DebuggableAttribute.DebuggingModes.DisableOptimizations
                : flags | DebuggableAttribute.DebuggingModes.DisableOptimizations;
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(position), (int)flags);

            string unique = Guid.NewGuid().ToString("N");
            string next = $"{programFile}.{unique}.next";
            string former = $"{programFile}.{unique}{FormerEnding}";
            File.WriteAllBytes(next, file);
            File.SetLastWriteTimeUtc(next, File.GetLastWriteTimeUtc(programFile).AddMilliseconds(1));
            File.Move(programFile, former);
            try
            {
                File.Move(next, programFile);
            }
            catch
            {
                File.Move(former, programFile);
                File.Delete(next);
                throw;
            }
        }

        private const string FormerEnding = ".former";

        /// <summary>Removes files moved aside earlier; one still in use by another copy stays.</summary>
        private static void RemoveFormerFiles(string programFile)
        {
            foreach (string former in Directory.EnumerateFiles(
                Path.GetDirectoryName(programFile)!, Path.GetFileName(programFile) + ".*" + FormerEnding))
            {
                try { File.Delete(former); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static DebuggableAttribute.DebuggingModes Flags(byte[] file, int position) =>
            (DebuggableAttribute.DebuggingModes)BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(position));

        /// <summary>
        /// Where in the file the four bytes of the assembly's <see cref="DebuggableAttribute"/>
        /// flags stand. The attribute's stored value is a length byte, a two-byte opening
        /// (01 00), the flags, and a two-byte count of named arguments.
        /// </summary>
        private static int FlagsPosition(byte[] file)
        {
            using var program = new PEReader(ImmutableCollectionsMarshal.AsImmutableArray(file));
            MetadataReader metadata = program.GetMetadataReader();
            foreach (CustomAttributeHandle handle in metadata.GetAssemblyDefinition().GetCustomAttributes())
            {
                CustomAttribute attribute = metadata.GetCustomAttribute(handle);
                if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
                EntityHandle parent = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
                if (parent.Kind != HandleKind.TypeReference) continue;
                TypeReference type = metadata.GetTypeReference((TypeReferenceHandle)parent);
                if (!metadata.StringComparer.Equals(type.Name, nameof(DebuggableAttribute))) continue;
                if (metadata.GetBlobReader(attribute.Value).Length != 8) continue;

                return program.PEHeaders.MetadataStartOffset
                    + metadata.GetHeapMetadataOffset(HeapIndex.Blob)
                    + metadata.GetHeapOffset(attribute.Value)
                    + 1 + 2;
            }
            throw new InvalidOperationException("The program file carries no DebuggableAttribute with flags.");
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
