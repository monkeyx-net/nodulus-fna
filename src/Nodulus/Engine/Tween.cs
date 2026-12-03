using System;
using System.Collections.Generic;

namespace Nodulus.Engine
{
    public delegate float EaseFn(float t);

    /// <summary>
    /// Easing curves matching the LeanTween types the original game used.
    /// </summary>
    public static class Ease
    {
        private const float Back = 1.70158f;

        public static float Linear(float t) => t;
        public static float InSine(float t) => 1f - (float) Math.Cos(t * Math.PI / 2);
        public static float OutSine(float t) => (float) Math.Sin(t * Math.PI / 2);
        public static float InOutSine(float t) => -((float) Math.Cos(Math.PI * t) - 1f) / 2f;
        public static float InBack(float t) => t * t * ((Back + 1f) * t - Back);
        public static float OutBack(float t) { t -= 1f; return t * t * ((Back + 1f) * t + Back) + 1f; }
        public static float InOutBack(float t)
        {
            const float s = Back * 1.525f;
            t *= 2f;
            if (t < 1f) return 0.5f * (t * t * ((s + 1f) * t - s));
            t -= 2f;
            return 0.5f * (t * t * ((s + 1f) * t + s) + 2f);
        }
        public static float InExpo(float t) => t <= 0f ? 0f : (float) Math.Pow(2, 10 * (t - 1));
        public static float OutExpo(float t) => t >= 1f ? 1f : 1f - (float) Math.Pow(2, -10 * t);

        /// <summary>Oscillates and returns to zero (LeanTween's easeShake).</summary>
        public static float Shake(float t) => (float) Math.Sin(t * Math.PI * 3) * (1f - t);

        /// <summary>Springy overshoot (LeanTween's easeSpring).</summary>
        public static float Spring(float t)
        {
            var v = (float) ((Math.Sin(t * Math.PI * (0.2f + 2.5f * t * t * t)) * Math.Pow(1f - t, 2.2f) + t) * (1f + 1.2f * (1f - t)));
            return v;
        }
    }

    public sealed class Tween
    {
        internal object Target;
        internal float Delay;
        internal float Duration;
        internal float Time;
        internal EaseFn EaseFn = Ease.Linear;
        internal Action<float> Update;
        internal Action Complete;
        internal Action Start;
        internal int Loops;      // remaining ping-pong legs; -1 for forever
        internal bool Reverse;
        internal bool Started;

        public bool Done { get; internal set; }

        public Tween SetDelay(float delay) { Delay = Math.Max(0f, delay); return this; }
        public Tween SetEase(EaseFn ease) { EaseFn = ease ?? Ease.Linear; return this; }
        public Tween OnComplete(Action complete) { Complete = complete; return this; }
        public Tween OnStart(Action start) { Start = start; return this; }

        /// <summary>Plays forward then back. loops = number of round trips, -1 for forever.</summary>
        public Tween PingPong(int loops = -1) { Loops = loops < 0 ? -1 : loops * 2 - 1; return this; }

        public void Cancel() => Done = true;
    }

    /// <summary>
    /// A small tween engine standing in for LeanTween. Tweens are keyed by a target object so they can be
    /// cancelled or queried together, like LeanTween.cancel(gameObject).
    /// </summary>
    public static class Tweens
    {
        private static readonly List<Tween> Active = new List<Tween>();
        private static readonly List<Tween> Added = new List<Tween>();

        /// <summary>Calls update with the eased progress (0..1, may overshoot) every frame.</summary>
        public static Tween Value(object target, float duration, Action<float> update)
        {
            var tween = new Tween { Target = target, Duration = Math.Max(0f, duration), Update = update };
            Added.Add(tween);
            return tween;
        }

        public static Tween Value(object target, float from, float to, float duration, Action<float> update)
        {
            return Value(target, duration, p => update(from + (to - from) * p));
        }

        /// <summary>
        /// Calls apply with the change in (eased progress * amount) since the last frame. Several of these can
        /// run on the same property at once and their effects add up, which suits relative rotations.
        /// </summary>
        public static Tween Delta(object target, float duration, float amount, Action<float> apply)
        {
            var last = 0f;
            return Value(target, duration, p => {
                var v = p * amount;
                apply(v - last);
                last = v;
            });
        }

        public static Tween Delay(object target, float delay, Action action)
        {
            return Value(target, 0f, _ => { }).SetDelay(delay).OnComplete(action);
        }

        public static void Cancel(object target)
        {
            foreach (var t in Active) if (ReferenceEquals(t.Target, target)) t.Done = true;
            foreach (var t in Added) if (ReferenceEquals(t.Target, target)) t.Done = true;
        }

        public static bool IsTweening(object target)
        {
            foreach (var t in Active) if (!t.Done && ReferenceEquals(t.Target, target)) return true;
            foreach (var t in Added) if (!t.Done && ReferenceEquals(t.Target, target)) return true;
            return false;
        }

        public static void Clear()
        {
            Active.Clear();
            Added.Clear();
        }

        public static void Update(float dt)
        {
            Active.AddRange(Added);
            Added.Clear();

            for (var i = 0; i < Active.Count; i++) {
                var t = Active[i];
                if (t.Done) continue;

                var step = dt;
                if (t.Delay > 0f) {
                    t.Delay -= dt;
                    if (t.Delay > 0f) continue;
                    step = -t.Delay;
                    t.Delay = 0f;
                }

                if (!t.Started) {
                    t.Started = true;
                    t.Start?.Invoke();
                }

                t.Time += step;
                var finished = t.Duration <= 0f || t.Time >= t.Duration;
                var p = t.Duration <= 0f ? 1f : Math.Min(1f, t.Time / t.Duration);
                var leg = t.Reverse ? 1f - p : p;
                t.Update?.Invoke(t.EaseFn(leg));

                if (!finished) continue;

                if (t.Loops != 0) {
                    if (t.Loops > 0) t.Loops--;
                    t.Reverse = !t.Reverse;
                    t.Time = 0f;
                    continue;
                }

                t.Done = true;
                t.Complete?.Invoke();
            }

            Active.RemoveAll(t => t.Done);
        }
    }
}
