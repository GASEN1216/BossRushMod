using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 沿路开走的车。路线是后轴走的线，离线避开所有实物算好；车身照前后轴的高低抬头，弯里往外侧微微一倒，
    /// 弯急就慢，前头站着主角就刹住。只在起步到收走这一段逐帧走，停着的车不进每帧。
    /// </summary>
    internal sealed class MoonwatchDrive
    {
        private const float Pace = .25f, Pull = 1.1f, Brake = 2.6f, Ease = 1.5f, Grip = 3.4f;
        private readonly List<Vector3> line = new List<Vector3>();
        private readonly float[] turn, limit;
        private readonly Quaternion parked;
        private readonly float rear, nose, side;
        private float speed, lean, lift;

        internal Transform Body { get; private set; }
        internal float Travelled { get; private set; }
        internal bool Arrived { get { return Travelled >= Length - .05f; } }
        private float Length { get { return (line.Count - 1) * Pace; } }

        /// <param name="way">后轴的路线，x、y、z 依次排</param>
        /// <param name="course">停着时车头朝哪，0 朝东、90 朝北</param>
        /// <param name="rear">后轴在车身中心后头多远</param>
        /// <param name="nose">车头在中心前头多远</param>
        /// <param name="side">车身半宽</param>
        /// <param name="top">直道上的车速</param>
        internal MoonwatchDrive(Transform body, float[] way, float course, float rear, float nose, float side, float top)
        {
            Body = body;
            this.rear = rear;
            this.nose = nose;
            this.side = side;
            Vector3 ahead = Way(course);
            parked = Quaternion.LookRotation(ahead);
            int n = way.Length / 3;
            var knots = new Vector3[n + 2];
            for (int i = 0; i < n; i++) knots[i + 1] = new Vector3(way[3 * i], way[3 * i + 1], way[3 * i + 2]);
            // 头尾各补一个点：起步顺着停车的朝向走
            knots[0] = knots[2] - ahead * (2 * Vector3.Distance(knots[1], knots[2]));
            knots[n + 1] = 2 * knots[n] - knots[n - 1];
            line.Add(knots[1]);
            Vector3 last = knots[1];
            float left = Pace;
            for (int i = 1; i < n; i++)
                for (int k = 1; k <= 24; k++)
                {
                    Vector3 p = Curve(knots[i - 1], knots[i], knots[i + 1], knots[i + 2], k / 24f);
                    float gap = Vector3.Distance(last, p);
                    while (gap >= left)
                    {
                        last = Vector3.Lerp(last, p, left / gap);
                        line.Add(last);
                        gap = Vector3.Distance(last, p);
                        left = Pace;
                    }
                    left -= gap;
                    last = p;
                }
            turn = new float[line.Count];
            limit = new float[line.Count];
            for (int i = 0; i < turn.Length; i++)
            {
                Vector3 along = line[Mathf.Min(i + 2, line.Count - 1)] - line[Mathf.Max(i - 2, 0)];
                float angle = Mathf.Atan2(along.z, along.x) * Mathf.Rad2Deg;
                turn[i] = i == 0 ? angle : turn[i - 1] + Mathf.DeltaAngle(turn[i - 1], angle);
            }
            // 头两米把取样带来的一点朝向差抹平，起步不许跳一下
            float off = Mathf.DeltaAngle(turn[0], course);
            for (int i = 0; i < 8 && i < turn.Length; i++) turn[i] += off * (1 - i / 8f);
            for (int i = turn.Length - 2; i >= 0; i--)
            {
                float bend = Mathf.Abs(Bend(i)), room = limit[i + 1] * limit[i + 1] + 2 * Ease * Pace;
                limit[i] = Mathf.Min(top, Mathf.Sqrt(Mathf.Min(room, Grip / Mathf.Max(bend, .001f))));
            }
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
        }

        private static Vector3 Way(float degrees)
        {
            return new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0, Mathf.Sin(degrees * Mathf.Deg2Rad));
        }

        /// <summary>这一步的弯有多急，往左为正，单位 1/米。</summary>
        private float Bend(int i)
        {
            int a = Mathf.Max(i - 2, 0), b = Mathf.Min(i + 2, turn.Length - 1);
            return (turn[b] - turn[a]) * Mathf.Deg2Rad / ((b - a) * Pace);
        }

        private Vector3 At(float along)
        {
            float f = Mathf.Clamp(along / Pace, 0, line.Count - 1.001f);
            int i = (int)f;
            return Vector3.Lerp(line[i], line[i + 1], f - i);
        }

        /// <summary>
        /// 这个位置挡不挡路：一步一步往前推到刹得住的地方，每一步都看车头正前方那一条。
        /// 路线是后轴走的，车头在它前头五米多，弯里甩在路线外侧，路线走完时也还伸在外头，不能只拿路线上的点来比。
        /// </summary>
        internal bool InTheWay(Vector3 at)
        {
            float front = rear + nose;
            int to = Mathf.Min(line.Count - 1, (int)((Travelled + 1.6f + speed * speed / (2 * Brake)) / Pace) + 1);
            for (int i = (int)(Travelled / Pace); i <= to; i++)
            {
                Vector3 ahead = Way(turn[i]);
                float x = at.x - line[i].x, z = at.z - line[i].z, along = x * ahead.x + z * ahead.z;
                if (along > front - .4f && along < front + .5f && Mathf.Abs(x * ahead.z - z * ahead.x) < side + .55f)
                    return Mathf.Abs(line[i].y - at.y) < 2.5f;
            }
            return false;
        }

        internal void Step(float dt, bool blocked)
        {
            float f = Mathf.Clamp(Travelled / Pace, 0, line.Count - 1.001f), was = speed;
            int i = (int)f;
            float want = blocked ? 0 : Mathf.Max(.3f, Mathf.Lerp(limit[i], limit[i + 1], f - i));
            speed = Mathf.MoveTowards(speed, want, (want < speed ? Brake : Pull) * dt);
            Travelled = Mathf.Min(Length, Travelled + speed * dt);
            float soft = 1 - Mathf.Exp(-4 * dt);
            lean = Mathf.Lerp(lean, Mathf.Clamp(speed * speed * Bend(i) * .5f, -1.6f, 1.6f), soft);      // 左弯往右倒
            lift = Mathf.Lerp(lift, Mathf.Clamp((speed - was) / dt * .5f, -1.2f, .6f), soft);            // 起步抬头，刹车点头
            Vector3 back = At(Travelled), front = At(Travelled + 2 * rear);
            Vector3 along = Way(Mathf.Lerp(turn[i], turn[i + 1], f - i));
            Quaternion now = Quaternion.LookRotation(along) *
                Quaternion.Euler(-Mathf.Atan2(front.y - back.y, 2 * rear) * Mathf.Rad2Deg - lift, 0, -lean);
            Vector3 at = back + along * rear;
            at.y = (back.y + front.y) / 2;
            Body.SetPositionAndRotation(at, now * Quaternion.Inverse(parked));
        }
    }

    internal sealed partial class MoonwatchSession
    {
        // 大巴从站台西头掉头上坡，往北出游客中心；后轴每 2.4 米一个点
        private static readonly float[] CoachWay =
        {
            400.96f, 9.5f, -192.25f, 398.7f, 9.5f, -191.41f, 396.71f, 9.5f, -190.07f, 395.71f, 9.5f, -187.88f, 395f, 9.5f, -185.58f, 394.5f, 9.5f, -183.22f,
            394.23f, 9.5f, -180.83f, 394.14f, 9.5f, -178.42f, 394.2f, 9.5f, -176.01f, 394.37f, 9.5f, -173.61f, 394.63f, 9.5f, -171.21f, 395f, 9.5f, -168.83f,
            395.45f, 9.5f, -166.46f, 395.99f, 9.5f, -164.11f, 396.59f, 9.5f, -161.77f, 397.24f, 9.5f, -159.45f, 397.93f, 9.5f, -157.14f, 398.67f, 9.5f, -154.85f,
            399.46f, 9.5f, -152.57f, 400.27f, 9.5f, -150.3f, 401.12f, 9.5f, -148.04f, 402.05f, 9.5f, -145.82f, 403.4f, 9.51f, -143.83f, 404.91f, 9.66f, -141.95f,
            406.47f, 9.8f, -140.12f, 408.08f, 9.89f, -138.32f, 409.75f, 9.91f, -136.58f, 411.46f, 9.94f, -134.88f, 413.21f, 9.96f, -133.23f, 415f, 9.98f, -131.61f,
            416.8f, 10f, -130f, 418.6f, 10.03f, -128.4f, 420.38f, 10.07f, -126.78f, 422.14f, 10.1f, -125.13f, 423.88f, 10.15f, -123.45f, 425.53f, 10.19f, -121.7f,
            426.81f, 10.24f, -119.66f, 428.03f, 10.29f, -117.58f, 429.44f, 10.34f, -115.63f, 430.89f, 10.4f, -113.7f, 432.3f, 10.47f, -111.75f
        };

        // 运兽车出兽栏往南，到林场路口掉头朝西
        private static readonly float[] VanWay =
        {
            -84.1f, 7f, -191.61f, -82.89f, 7f, -193.7f, -81.92f, 6.89f, -195.91f, -80.98f, 6.84f, -198.14f, -80.08f, 6.75f, -200.39f, -79.23f, 6.64f, -202.65f,
            -78.41f, 6.54f, -204.93f, -77.57f, 6.44f, -207.2f, -76.69f, 6.36f, -209.45f, -75.77f, 6.26f, -211.68f, -74.82f, 6.16f, -213.91f, -73.88f, 6.07f, -216.14f,
            -72.98f, 6f, -218.39f, -72.17f, 5.95f, -220.66f, -71.45f, 5.91f, -222.97f, -70.83f, 5.85f, -225.31f, -70.29f, 5.81f, -227.67f, -69.77f, 5.77f, -230.03f,
            -69.26f, 5.72f, -232.39f, -68.74f, 5.67f, -234.76f, -68.38f, 5.64f, -237.14f, -68.53f, 5.64f, -239.55f, -68.83f, 5.65f, -241.96f, -69.25f, 5.69f, -244.34f,
            -69.99f, 5.78f, -246.63f, -71.89f, 5.97f, -248f, -74.19f, 6.16f, -248.76f, -76.55f, 6.36f, -249.27f, -78.96f, 6.54f, -249.52f, -81.38f, 6.78f, -249.59f,
            -83.79f, 6.94f, -249.58f, -86.21f, 7f, -249.53f, -88.63f, 7f, -249.46f, -91.05f, 7f, -249.4f, -93.47f, 7f, -249.34f, -95.88f, 7f, -249.27f,
            -98.3f, 7f, -249.21f, -100.72f, 7f, -249.14f, -103.14f, 7f, -249.08f, -105.56f, 7f, -249.01f, -107.97f, 7f, -248.95f, -110.39f, 7f, -248.9f,
            -112.81f, 7f, -248.86f, -115.23f, 7f, -248.85f, -117.65f, 7f, -248.86f, -120.07f, 7f, -248.9f, -122.49f, 7f, -248.96f, -124.9f, 7f, -249.02f,
            -127.32f, 7f, -249.08f, -129.74f, 7f, -249.23f, -132.15f, 7f, -249.39f, -134.57f, 7f, -249.52f, -136.98f, 7f, -249.6f, -139.4f, 7f, -249.62f,
            -141.82f, 7f, -249.6f, -144.24f, 7f, -249.55f, -146.66f, 7f, -249.49f, -149.07f, 7f, -249.42f, -151.49f, 7f, -249.34f, -153.91f, 7f, -249.24f,
            -156.32f, 7f, -249.12f, -158.74f, 7f, -248.96f, -159.94f, 7f, -248.82f
        };

        private MoonwatchDrive coachRide, vanRide;
        private Transform luggage;
        private float nextHorn;
        private bool coachGone, vanGone, boarding;

        /// <summary>
        /// 看得见的动作逐帧走：两辆车、沙盘的闸板、茶馆门板、压下来的激光。别的事仍在四分之一秒一趟的慢节拍里。
        /// 没有东西在动就直接返回。
        /// </summary>
        private void MoveValley(float dt)
        {
            if (coachRide != null) RideCoach(dt);
            if (vanRide != null) RideVan(dt);
            if (modelUntil > 0 && elapsed - modelUntil < -35.5f) states.Move("model_gate", (elapsed - modelUntil + 40) / 4);
            if (teaStarted >= 0) TickTea();
            if (aimingLow && beacon && !dazzled) SweepLaser(Mathf.Clamp01((elapsed - sweepStart) / 6));
        }

        private bool Watching(Vector3 at, float distance)
        {
            return region == "main" && (player.transform.position - at).sqrMagnitude < distance * distance;
        }

        private const float CoachBoardingSeconds = 3f;

        private void DriveAway()
        {
            if (luggage && !Watching(luggage.position, 40))
            {
                Destroy(luggage.gameObject);
                luggage = null;
            }
            if (departure <= 0 || !Bus) return;
            Post driver = chiefs["dabasiji"];
            if (driver.Dead || driver.Issued && !driver.Alive) { StopCoach(); return; }
            if (elapsed < departure - CoachBoardingSeconds) return;

            // 即使在最后一刻交火，也要在脱战后留足三秒上车。交火期间由官方 AI 接管。
            var target = driver.Alive && driver.AI ? driver.AI.searchedEnemy : null;
            if (target && !target.IsDead)
            {
                departure = elapsed + CoachBoardingSeconds;
                if (boarding && driver.March?.Id == "board") driver.March = null;
                boarding = false;
                return;
            }
            if (!boarding && driver.Alive && driver.AI && !driver.Sleeping)
            {
                boarding = true;
                driver.March = new Route { Id = "board", Points = new[] { CoachDoor }, Wait = new float[1] };
            }
            if (elapsed < departure) return;
            // 没装上车的行李留在站台上，等主角走远了再收
            var platform = root.transform.Find("States/outer.bus/bus_on");
            luggage = new GameObject("CoachLuggage").transform;
            luggage.SetParent(root.transform, false);
            luggage.position = new Vector3(398, 9.5f, -199);
            foreach (var part in platform.GetComponentsInChildren<Renderer>(true))
                if (part.name != "VIS_Prop_p008") part.transform.SetParent(luggage, true);
            // 开走后导航会开放站台。旧碰撞留在 bus_on，随 StartMotion 一起停用，
            // 不让已经开放的通道中央残留一排挡住守备的箱子。
            states.StartMotion("outer.bus", "bus");
            Bus = false;
            Transform body = states.Mover("bus");
            coachRide = new MoonwatchDrive(body, CoachWay, 167.34f, 1.85f, 3.45f, 1.28f, 8.5f);
            sounds.Stop("coach_idle_loop");
            sounds.Play("coach_idle_loop", body, true);
            sounds.Play("coach_leave", body);
            map?.Invalidate();
            if (!driver.Alive) return;
            driver.Unbind();
            driver.Dead = true;
            driver.Actor.gameObject.SetActive(false);
            Destroy(driver.Actor.gameObject);
        }

        private static readonly Vector3 CoachDoor = new Vector3(396.2f, 9.5f, -193.5f);

        private void RideCoach(float dt)
        {
            bool blocked = region == "main" && coachRide.InTheWay(player.transform.position);
            coachRide.Step(dt, blocked);
            if (blocked && elapsed >= nextHorn)
            {
                nextHorn = elapsed + 3;
                sounds.Play("coach_horn", coachRide.Body);
            }
            PlaceTail();
            if (!coachGone && coachRide.Travelled > 8.5f)
            {
                coachGone = true;
                states.Switch("outer.bus", "bus_off", FloodPhase == "peak", Wet, closedDoors);
            }
            if (!coachRide.Arrived || Watching(coachRide.Body.position, 36)) return;
            states.EndMotion("outer.bus", "bus");
            coachRide = null;
            StopCoach();
        }

        private void RideVan(float dt)
        {
            vanRide.Step(dt, region == "main" && vanRide.InTheWay(player.transform.position));
            if (!vanGone && vanRide.Travelled > 6)
            {
                vanGone = true;
                ChangeField("outer.van", "van_out");
            }
            if (!vanRide.Arrived || Watching(vanRide.Body.position, 36)) return;
            states.EndMotion("outer.van", "van");
            vanRide = null;
        }
    }
}
