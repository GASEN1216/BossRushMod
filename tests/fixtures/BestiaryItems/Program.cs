using System;
using System.Text;
using BossRush;

internal static partial class Program
{
    private static int checks;

    private static void Check(bool condition, string label)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(label);
    }

    private static void Eq<T>(T expected, T actual, string label)
    {
        checks++;
        if (!Equals(expected, actual)) throw new InvalidOperationException(label + "：期望 " + expected + "，实际 " + actual);
    }

    private static int Main()
    {
        // 中文 Windows 的控制台默认 GBK，回归入口按 UTF-8 读日志；失败原因自己按 UTF-8 打出来，日志里才读得懂是哪条断言。
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            CatalogTests();
            DropTests();
            RecipeTests();
            SetTests();
            RegistryTests();
            TraitTests();
            ConsumableUseTests();
        }
        catch (Exception e)
        {
            Console.WriteLine("FAIL after " + checks + " assertions: " + e.Message);
            Console.WriteLine(e.StackTrace);
            return 1;
        }
        Console.WriteLine("PASS: " + checks + " production-linked BestiaryItems assertions");
        return 0;
    }
}
