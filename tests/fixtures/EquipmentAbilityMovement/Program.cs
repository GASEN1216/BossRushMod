using System;
using System.Reflection;
using BossRush;
using BossRush.Common.Equipment;
using UnityEngine;

internal static class Program
{
    private static int assertions;
    private static int failures;
    private static int firstChance;
    private static bool sink;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) { failures++; Console.WriteLine("FAIL " + message); }
    }

    private static T Bind<T>(object target, Type owner, string method) where T : class
    {
        return (T)(object)Delegate.CreateDelegate(typeof(T), target, owner.GetMethod(method, Hidden));
    }

    private static object Get(object target, Type owner, string field) { return owner.GetField(field, Hidden).GetValue(target); }
    private static void Set(object target, Type owner, string field, object value) { owner.GetField(field, Hidden).SetValue(target, value); }

    /// <summary>当前线程在 n 次调用里分配了多少托管字节。先热身，量两遍取小的那次。</summary>
    private static long Allocated(Action body, int n)
    {
        for (int i = 0; i < 2000; i++) body();
        long best = long.MaxValue;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < n; i++) body();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (bytes < best) best = bytes;
        }
        return best;
    }

    private static CharacterMainControl NewCharacter(string name, out Movement movement, out ECM2.CharacterMovement body)
    {
        GameObject go = new GameObject(name);
        CharacterMainControl character = go.AddComponent<CharacterMainControl>();
        movement = NewMovement(go, out body);
        character.movementControl = movement;
        return character;
    }

    private static Movement NewMovement(GameObject go, out ECM2.CharacterMovement body)
    {
        Movement movement = go.AddComponent<Movement>();
        body = go.AddComponent<ECM2.CharacterMovement>();
        movement.Attach(body);
        return movement;
    }

    private static void Main()
    {
        AppDomain.CurrentDomain.FirstChanceException += (sender, e) => firstChance++;

        Movement firstMove, secondMove, replaced;
        ECM2.CharacterMovement firstBody, secondBody, replacedBody;
        CharacterMainControl first = NewCharacter("FirstCharacter", out firstMove, out firstBody);
        CharacterMainControl second = NewCharacter("SecondCharacter", out secondMove, out secondBody);
        CA_Flight action = new GameObject("FlightAction").AddComponent<CA_Flight>();
        action.characterController = first;

        Type baseType = typeof(EquipmentAbilityAction), flightType = typeof(CA_Flight);
        Func<bool> isOnGround = Bind<Func<bool>>(action, baseType, "IsOnGround");
        Action<float> pause = Bind<Action<float>>(action, baseType, "PauseGroundConstraint");
        Action update = Bind<Action>(action, baseType, "Update");
        Action updatePlatform = Bind<Action>(action, flightType, "UpdateFlightPlatform");
        Action fixedUpdate = Bind<Action>(action, flightType, "FixedUpdate");

        // ---------------- 落地判断 ----------------
        firstMove.Grounded = true;
        Check(isOnGround() && firstMove.GroundReads == 1, "落地判断读的是当前角色移动组件上的官方属性");
        firstMove.Grounded = false;
        Check(!isOnGround() && firstMove.GroundReads == 2, "每次都现读：离地后马上读到离地");

        replaced = NewMovement(first.gameObject, out replacedBody);
        replaced.Grounded = true;
        first.movementControl = replaced;
        Check(isOnGround() && replaced.GroundReads == 1 && firstMove.GroundReads == 2, "角色换了移动组件：读新的，旧的不再被问");

        secondMove.Grounded = false;
        action.characterController = second;
        Check(!isOnGround() && secondMove.GroundReads == 1 && replaced.GroundReads == 1, "动作换了角色：读新角色的，不带着上一个角色的结果");
        secondMove.Grounded = true;
        Check(isOnGround() && secondMove.GroundReads == 2, "新角色落地后读到落地");

        secondMove.ThrowOnGroundRead = true;
        bool threw = false, value = true;
        try { value = isOnGround(); } catch (Exception) { threw = true; }
        Check(!threw && !value, "官方属性内部抛异常时当作不在地面，不往外抛");
        secondMove.ThrowOnGroundRead = false;

        int readsBeforeDestroy = secondMove.GroundReads;
        UnityEngine.Object.Destroy(secondMove);
        Check(!isOnGround() && secondMove.GroundReads == readsBeforeDestroy, "移动组件已销毁：当作不在地面，不去读已销毁的组件");
        secondMove = NewMovement(second.gameObject, out secondBody);
        secondMove.Grounded = true;
        second.movementControl = secondMove;
        Check(isOnGround() && secondMove.GroundReads == 1, "换上新的移动组件后照常读到落地");
        second.movementControl = null;
        Check(!isOnGround(), "角色没有移动组件时不在地面");
        second.movementControl = secondMove;
        action.characterController = null;
        Check(!isOnGround(), "没有角色时不在地面");

        action.characterController = first;
        replaced.Grounded = true;
        long groundBytes = Allocated(() => { sink ^= isOnGround(); }, 20000);
        Check(groundBytes == 0, "落地判断不分配托管内存（不走反射、不装箱返回值），实际 " + groundBytes + " 字节 / 20000 次");

        // 冷却靠它收尾：没落地时留着，落地后清掉
        Set(action, baseType, "isCoolingDown", true);
        replaced.Grounded = false;
        update();
        Check((bool)Get(action, baseType, "isCoolingDown"), "还没落地：冷却标记留着");
        replaced.Grounded = true;
        update();
        Check(!(bool)Get(action, baseType, "isCoolingDown"), "落地后冷却结束");

        // ---------------- 暂停地面约束 ----------------
        int pauses = replacedBody.Pauses;
        pause(0.5f);
        Check(replacedBody.Pauses == pauses + 1 && replacedBody.LastPause == 0.5f, "暂停地面约束调到当前角色的移动体上，时长原样传到");
        action.characterController = second;
        pause(1.25f);
        Check(secondBody.Pauses == 1 && secondBody.LastPause == 1.25f && replacedBody.Pauses == pauses + 1, "动作换了角色以后调新角色的移动体，旧的不再被调");
        secondMove.Attach(null);
        threw = false;
        try { pause(1f); } catch (Exception) { threw = true; }
        Check(!threw && secondBody.Pauses == 1, "角色没有移动体时不调、不抛");
        secondMove.Attach(secondBody);
        action.characterController = null;
        threw = false;
        try { pause(1f); } catch (Exception) { threw = true; }
        Check(!threw && secondBody.Pauses == 1 && replacedBody.Pauses == pauses + 1, "没有角色时不调、不抛");

        action.characterController = first;
        long pauseBytes = Allocated(() => pause(0.5f), 20000);
        Check(pauseBytes == 0, "暂停地面约束不分配托管内存（不为参数开数组、不装箱），实际 " + pauseBytes + " 字节 / 20000 次");

        // ---------------- 飞行：速度属性写不了，靠改位置上升 ----------------
        Check((Type)Get(null, baseType, "characterMovementType") == typeof(ECM2.CharacterMovement), "生产按名字找到了移动体类型");
        flightType.GetMethod("CacheMoveSpeedReflection", Hidden).Invoke(null, null);
        Check((bool)Get(null, flightType, "reflectionCached") && Get(null, flightType, "velocityProperty") == null,
            "官方的速度属性是只读的 ref 属性：缓存时就不留它，后面不再白试");

        Set(action, flightType, "flightPlatform", new GameObject("FlightPlatform"));
        Set(action, flightType, "pendingVerticalDelta", 2f);
        Time.fixedDeltaTime = 0.02f;
        first.transform.position = new Vector3(1f, 10f, 2f);
        int reads = replacedBody.VelocityReads, thrown = firstChance;
        for (int i = 0; i < 100; i++) updatePlatform();
        Check(firstChance == thrown, "飞行的每个物理帧不再抛异常，实际抛了 " + (firstChance - thrown) + " 次 / 100 帧");
        Check(replacedBody.VelocityReads == reads, "没有再去碰写不了的速度属性");
        Vector3 after = first.transform.position;
        Check(Math.Abs(after.y - 14f) < 1e-3f && after.x == 1f && after.z == 2f, "飞行照旧靠改位置上升：每个物理帧升「竖直增量 × 步长」，实际 y=" + after.y);
        Check(replacedBody.VelocityNow.y == 0f, "官方移动体自己的速度没被改");

        Set(action, flightType, "pendingVerticalDelta", 0f);
        updatePlatform();
        Check(first.transform.position.y == after.y, "竖直增量为 0 时不挪位置");
        Set(action, flightType, "pendingVerticalDelta", 2f);
        long flightBytes = Allocated(updatePlatform, 20000);
        Check(flightBytes == 0, "飞行的物理帧更新不分配托管内存，实际 " + flightBytes + " 字节 / 20000 次");

        // ---------------- 起飞、飞一帧、停下：走生产的整条链 ----------------
        UnityEngine.Object.Destroy((GameObject)Get(action, flightType, "flightPlatform"));
        Set(action, flightType, "flightPlatform", null);
        first.transform.position = new Vector3(0f, 5f, 0f);
        pauses = replacedBody.Pauses;
        float stamina = first.CurrentStamina;
        Check(action.StartActionByCharacter(first) && action.Running, "飞行能启动");
        Check(replacedBody.Pauses == pauses + 1 && first.CurrentStamina == stamina - FlightConfig.Instance.StartupStaminaCost, "启动时暂停一次地面约束、扣启动体力");
        Check((GameObject)Get(action, flightType, "flightPlatform") != null && FlightCloudEffect.Created == 1, "启动时建了脚下的平台和云雾");
        action.UpdateAction(0.02f);
        Check(replacedBody.Pauses == pauses + 2 && (float)Get(action, flightType, "pendingVerticalDelta") > 0f, "飞行中每帧续一次地面约束，并算出向上的竖直增量");
        thrown = firstChance; reads = replacedBody.VelocityReads;
        float y0 = first.transform.position.y;
        fixedUpdate();
        Check(first.transform.position.y > y0 && firstChance == thrown && replacedBody.VelocityReads == reads, "物理帧里靠改位置升上去，没有抛异常、没碰速度属性");
        thrown = firstChance;
        Check(action.StopAction() && !action.Running, "飞行能停下");
        Check(firstChance == thrown, "停下时不再因为写不了速度抛异常，实际抛了 " + (firstChance - thrown) + " 次");
        Check((GameObject)Get(action, flightType, "flightPlatform") == null && FlightCloudEffect.Stopped == 1 && (float)Get(action, flightType, "pendingVerticalDelta") == 0f,
            "停下时收掉平台和云雾，竖直增量清零");
        Check((bool)Get(action, baseType, "isCoolingDown"), "停下后进入冷却，等落地判断来收尾");
        y0 = first.transform.position.y;
        fixedUpdate();
        Check(first.transform.position.y == y0, "停下以后物理帧不再挪位置");

        Console.WriteLine("EquipmentAbilityMovement: " + (failures == 0 ? "PASS" : "FAIL") +
            " (" + assertions + " assertions, " + failures + " failures)");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }
}
