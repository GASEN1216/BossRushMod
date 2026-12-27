using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace BossRush
{
    /// <summary>Unity Mono 的 SHA256Cng 仍走托管实现。Windows 优先用系统 CNG，其他平台保留原有逐字节校验。</summary>
    internal sealed class BossRushCoopFileHash : IDisposable
    {
        private IntPtr algorithm;

        internal BossRushCoopFileHash(bool useWindowsProvider)
        {
            if (!useWindowsProvider) return;
            try
            {
                IntPtr handle;
                if (BCryptOpenAlgorithmProvider(out handle, "SHA256", null, 0) == 0) algorithm = handle;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            catch (BadImageFormatException) { }
        }

        internal byte[] Compute(FileStream stream, byte[] buffer, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (algorithm != IntPtr.Zero)
            {
                try
                {
                    byte[] hash = TryComputeWindows(stream, buffer, token);
                    if (hash != null) return hash;
                }
                catch (EntryPointNotFoundException) { }
                // 原生调用失败时重读本文件，之后的文件全部用托管实现。读取错误和取消照常上抛。
                Dispose();
                stream.Position = 0;
            }
            using (var content = SHA256.Create())
            {
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    content.TransformBlock(buffer, 0, read, buffer, 0);
                }
                content.TransformFinalBlock(new byte[0], 0, 0);
                return content.Hash;
            }
        }

        private byte[] TryComputeWindows(FileStream stream, byte[] buffer, CancellationToken token)
        {
            IntPtr hash;
            if (BCryptCreateHash(algorithm, out hash, IntPtr.Zero, 0, IntPtr.Zero, 0, 0) != 0) return null;
            try
            {
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    if (BCryptHashData(hash, buffer, read, 0) != 0) return null;
                }
                byte[] digest = new byte[32];
                return BCryptFinishHash(hash, digest, digest.Length, 0) == 0 ? digest : null;
            }
            finally { BCryptDestroyHash(hash); }
        }

        public void Dispose()
        {
            if (algorithm == IntPtr.Zero) return;
            try { BCryptCloseAlgorithmProvider(algorithm, 0); }
            catch (EntryPointNotFoundException) { }
            algorithm = IntPtr.Zero;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr handle, string name, string implementation, int flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll")]
        private static extern int BCryptCreateHash(IntPtr algorithm, out IntPtr hash, IntPtr storage, int storageSize, IntPtr secret, int secretSize, int flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll")]
        private static extern int BCryptHashData(IntPtr hash, [In] byte[] data, int length, int flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll")]
        private static extern int BCryptFinishHash(IntPtr hash, [Out] byte[] digest, int length, int flags);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll")]
        private static extern int BCryptDestroyHash(IntPtr hash);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("bcrypt.dll")]
        private static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm, int flags);
    }
}
