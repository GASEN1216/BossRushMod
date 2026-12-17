using System;
using System.Reflection;
using System.Text;

namespace BossRush
{
    /// <summary>
    /// 原生 COOP 依赖 LiteNetLibLoader 载入的 LiteNetLib。官方按模组列表顺序逐个激活，
    /// COOP 排在 LiteNetLibLoader 前面时，它的网络类型会永久载入失败（Mono 缓存类型失败），重启前整局都不能联网。
    /// 这里只负责识别这种情况和给出玩家能照做的提示，不改模组顺序。
    /// </summary>
    internal static class BossRushCoopNativeDependency
    {
        internal const string AssemblyName = "LiteNetLib";

        internal static bool IsLoaded()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { if (string.Equals(assembly.GetName().Name, AssemblyName, StringComparison.OrdinalIgnoreCase)) return true; }
                catch (Exception) { /* 动态程序集取名失败时跳过 */ }
            }
            return false;
        }

        /// <summary>异常链里有「载入 LiteNetLib 失败」的类型或程序集载入错误。</summary>
        internal static bool IsMissing(Exception error)
        {
            for (Exception e = error; e != null; e = e.InnerException)
            {
                bool loadFailure = e is TypeLoadException || e is System.IO.FileNotFoundException || e is System.IO.FileLoadException
                    || e is ReflectionTypeLoadException || e is TypeInitializationException;
                if (loadFailure && e.Message != null && e.Message.IndexOf(AssemblyName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>日志用：把外层「调用目标抛出异常」与真正原因一起写出来。</summary>
        internal static string Describe(Exception error)
        {
            var text = new StringBuilder();
            int depth = 0;
            for (Exception e = error; e != null && depth < 4; e = e.InnerException, depth++)
            {
                if (depth > 0) text.Append(" <- ");
                text.Append(e.GetType().Name).Append(": ").Append(e.Message);
            }
            return text.ToString();
        }
    }
}
