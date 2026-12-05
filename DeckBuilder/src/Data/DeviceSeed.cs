using System;
using System.Security.Principal;

namespace WeissDeckBuilder.Data
{
    /// <summary>
    /// A stable, process-independent token that identifies the machine (and
    /// Windows account) the builder is running on. The daily fortune and the
    /// daily card mix this token into their seed, so two devices no longer
    /// show the same draw on the same day while one device still keeps the
    /// same result for the whole day.
    ///
    /// Nothing is written to disk: the token is derived from the Windows
    /// installation id, the computer name, the user name and the user SID.
    /// Every source is optional; a locked-down machine that hides one of them
    /// simply contributes nothing instead of failing the landing page.
    /// </summary>
    internal static class DeviceSeed
    {
        private static readonly int CachedValue = Compute();

        /// <summary>Stable 31-bit token for the current machine + account.</summary>
        public static int Value
        {
            get { return CachedValue; }
        }

        /// <summary>
        /// Combines the available device signals with FNV-1a. The final
        /// avalanche spreads similar inputs (two computers with the same
        /// name prefix) over the whole range.
        /// </summary>
        private static int Compute()
        {
            unchecked
            {
                uint hash = 2166136261u;
                Mix(ref hash, Environment.MachineName);
                Mix(ref hash, Environment.UserName);
                Mix(ref hash, Environment.UserDomainName);
                Mix(ref hash, ReadMachineGuid());
                Mix(ref hash, ReadUserSid());

                hash ^= (uint)Environment.ProcessorCount;
                hash *= 16777619u;
                hash ^= hash >> 16;
                hash *= 0x85EBCA6Bu;
                hash ^= hash >> 13;
                hash *= 0xC2B2AE35u;
                hash ^= hash >> 16;
                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        /// <summary>FNV-1a over UTF-16 code units; culture never changes it.</summary>
        private static void Mix(ref uint hash, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            unchecked
            {
                hash ^= 0x1Fu;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
            }
        }

        /// <summary>
        /// Windows installation id from HKLM. It survives reboots and stays
        /// different even when two computers share the same name.
        /// </summary>
        private static string ReadMachineGuid()
        {
            try
            {
                object value = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography",
                    "MachineGuid", null);
                return value as string;
            }
            catch (Exception)
            {
                // A restricted registry view only means "use the other
                // signals"; it must never break the landing page.
                return null;
            }
        }

        /// <summary>
        /// The SID of the current Windows account, so two people sharing one
        /// computer still get their own fortune.
        /// </summary>
        private static string ReadUserSid()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    return identity == null || identity.User == null
                        ? null
                        : identity.User.Value;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
