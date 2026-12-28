using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;

namespace BossRush
{
    public class GameObject
    {
        internal bool destroyed;
        internal Action cleanup;
        public void Destroy() { cleanup?.Invoke(); destroyed = true; }
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
        public static bool operator ==(GameObject a, GameObject b)
            => ReferenceEquals(a,b) || ((ReferenceEquals(a,null) || a.destroyed) && (ReferenceEquals(b,null) || b.destroyed));
        public static bool operator !=(GameObject a, GameObject b) => !(a == b);
    }

    public struct Vector3
    {
        internal System.Numerics.Vector3 v;
        internal Vector3(float x,float y,float z) { v = new System.Numerics.Vector3(x,y,z); }
        public float sqrMagnitude => v.LengthSquared();
        public static Vector3 operator -(Vector3 x, Vector3 y) => new Vector3 { v = x.v-y.v };
    }

    public class Transform
    {
        readonly Matrix4x4 frame = Matrix4x4.CreateScale(0.25f, 1, 2) *
            Matrix4x4.CreateRotationY(0.8f) * Matrix4x4.CreateTranslation(12, 4, 5);
        public Vector3 TransformPoint(Vector3 p)
            => new Vector3 { v=System.Numerics.Vector3.Transform(p.v, frame) };
        public Vector3 InverseTransformPoint(Vector3 p)
        {
            Matrix4x4.Invert(frame, out var inverse);
            return new Vector3 { v=System.Numerics.Vector3.Transform(p.v, inverse) };
        }
    }
    public struct Bounds
    {
        readonly System.Numerics.Vector3 min, max;
        public Bounds(Vector3 center, Vector3 size) { min=center.v-size.v/2; max=center.v+size.v/2; }
        public Vector3 ClosestPoint(Vector3 p) => new Vector3 { v=System.Numerics.Vector3.Clamp(p.v,min,max) };
    }
    public class BoxCollider : GameObject
    {
        public Transform transform = new Transform();
        public Vector3 center = new Vector3(1, 1, 0), size = new Vector3(2, 2, 2);
        public bool enabled=true;
    }
    public class MonoBehaviour : GameObject
    {
        public BoxCollider box;
        public T GetComponent<T>() where T:class => box as T;
    }
    public class Collider : GameObject
    {
        public CharacterMainControl owner;
        public T GetComponent<T>() where T:class => null;
        public T GetComponentInParent<T>() where T:class => owner as T;
    }
    public class CharacterMainControl : GameObject
    {
        public static CharacterMainControl Main;
        public bool IsMainCharacter => this == Main;
        public event Action<CharacterMainControl,Vector3> OnSetPositionEvent;
        public int Listeners => OnSetPositionEvent?.GetInvocationList().Length ?? 0;
        public int Count;
        public void Move(Vector3 to) => OnSetPositionEvent?.Invoke(this,to);
        public void AddnearByHalfObsticles(List<GameObject> parts) => Count+=parts.Count;
        public void RemoveNearByHalfObsticles(List<GameObject> parts) => Count-=parts.Count;
    }
    internal static class Program
    {
        static void Main()
        {
            var hero = CharacterMainControl.Main = new CharacterMainControl();
            var trigger = new ModeFHalfObstacleTrigger { box = new BoxCollider() };
            var parts = new[] {new GameObject(),new GameObject()};
            trigger.SetRegisteredParts(parts);
            var a = new Collider {owner=hero};
            var b = new Collider {owner=hero};
            void Call(string method, params object[] values) =>
                trigger.GetType().GetMethod(method, BindingFlags.NonPublic|BindingFlags.Instance).Invoke(trigger, values);
            void Check(bool active,string name)
            {
                if(hero.Count!=(active?2:0) || hero.Listeners!=(active?1:0)) throw new Exception(name);
            }

            Call("OnTriggerEnter", new Collider {owner=new CharacterMainControl()});
            Check(false,"ignore NPC");
            Call("OnTriggerEnter",a);
            Call("OnTriggerEnter",b);
            Check(true,"shared registration");
            hero.Move(trigger.box.transform.TransformPoint(new Vector3(1,0,0)));
            Check(true,"small step");
            hero.Move(trigger.box.transform.TransformPoint(new Vector3(3,0,0)));
            Check(true,"still within 25 cm of compressed side");
            hero.Move(trigger.box.transform.TransformPoint(new Vector3(4,0,0)));
            Check(false,"outside rotated box despite world AABB overlap");
            Call("OnTriggerExit",a);
            Check(false,"late exit");
            Call("OnTriggerEnter",a);
            Check(true,"enter again");
            Call("OnTriggerExit",a);
            Check(false,"walk away");
            Call("OnTriggerEnter",a);
            trigger.SetRegisteredParts(parts);
            Check(false,"replace parts");
            Call("OnTriggerEnter",b);
            var root = new GameObject { cleanup=()=>{ Call("OnDisable"); Call("OnDestroy"); trigger.box.Destroy(); trigger.Destroy(); } };
            root.Destroy();
            Check(false,"scene unload");
            Console.WriteLine("Half cover registration PASS");
        }
    }
}
