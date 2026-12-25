using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VirtualCity
{
    // The few movements the screens need. Written out here so that the city needs no plugin; the
    // names are the ones most Unity programmers know. Internal: no clash with a tween plugin.
    enum Ease { Linear, InSine, OutSine, InOutSine, OutQuad, InBack, OutBack, OutBounce }
    enum LoopType { Restart, Yoyo }
    enum RotateMode { Fast, FastBeyond360 }

    sealed class Tween
    {
        internal UnityEngine.Object target, link;
        internal Action begin, done;            // begin: reads where the movement starts
        internal Action<float> set;
        internal float time, delay, clock;
        internal Ease ease = Ease.OutQuad;
        internal int loops = 1;
        internal LoopType loop;
        internal bool unscaled, relative, linked, begun, dead;

        internal Tween SetEase(Ease e) { ease = e; return this; }
        internal Tween SetDelay(float s) { delay = s; return this; }
        internal Tween SetUpdate(bool independent) { unscaled = independent; return this; }
        internal Tween SetLink(GameObject go) { link = go; linked = true; return this; }
        internal Tween SetLoops(int count, LoopType kind = LoopType.Restart) { loops = count; loop = kind; return this; }
        internal Tween SetRelative() { relative = true; return this; }
        internal Tween OnComplete(Action a) { done = a; return this; }

        internal static bool IsRunning(UnityEngine.Object target) => Runner.Has(target);

        internal void Step(float dt)
        {
            if (!target || linked && !link) { dead = true; return; }
            clock += dt;
            if (clock < delay) return;
            if (!begun) { begun = true; begin(); }
            float at = time <= 0 ? 1 : (clock - delay) / time;
            bool over = loops > 0 && at >= loops;
            int round = over ? loops - 1 : (int)at;
            float t = over ? 1 : at - round;
            if (loop == LoopType.Yoyo && (round & 1) == 1) t = 1 - t;
            set(Curve(ease, t));
            if (!over) return;
            dead = true;
            done?.Invoke();
        }
        static float Curve(Ease e, float t)
        {
            const float back = 1.70158f;
            switch (e)
            {
                case Ease.InSine: return 1 - Mathf.Cos(t * Mathf.PI / 2);
                case Ease.OutSine: return Mathf.Sin(t * Mathf.PI / 2);
                case Ease.InOutSine: return .5f - .5f * Mathf.Cos(t * Mathf.PI);
                case Ease.OutQuad: return t * (2 - t);
                case Ease.InBack: return t * t * ((back + 1) * t - back);
                case Ease.OutBack: t -= 1; return t * t * ((back + 1) * t + back) + 1;
                case Ease.OutBounce:
                    if (t < 1 / 2.75f) return 7.5625f * t * t;
                    if (t < 2 / 2.75f) { t -= 1.5f / 2.75f; return 7.5625f * t * t + .75f; }
                    if (t < 2.5f / 2.75f) { t -= 2.25f / 2.75f; return 7.5625f * t * t + .9375f; }
                    t -= 2.625f / 2.75f; return 7.5625f * t * t + .984375f;
                default: return t;
            }
        }
        sealed class Runner : MonoBehaviour
        {
            static Runner one;
            readonly List<Tween> all = new();
            internal static Tween Add(Tween t)
            {
                if (!one)
                {
                    one = new GameObject("Virtual City movements").AddComponent<Runner>();
                    one.gameObject.hideFlags = HideFlags.HideInHierarchy;
                    DontDestroyOnLoad(one.gameObject);
                }
                one.all.Add(t); return t;
            }
            internal static bool Has(UnityEngine.Object target)
            {
                if (one) foreach (var t in one.all) if (!t.dead && t.target == target) return true;
                return false;
            }
            internal static void Kill(UnityEngine.Object target)
            {
                if (one) foreach (var t in one.all) if (t.target == target) t.dead = true;
            }
            void Update()
            {
                // A long frame, as after loading, must not swallow a movement.
                float real = Mathf.Min(Time.unscaledDeltaTime, .15f), game = Time.deltaTime;
                for (int i = 0, n = all.Count; i < n; i++) if (!all[i].dead) all[i].Step(all[i].unscaled ? real : game);
                all.RemoveAll(t => t.dead);
            }
        }
        internal static Tween New(UnityEngine.Object target, float time) => Runner.Add(new Tween { target = target, time = time });
        internal static void Kill(UnityEngine.Object target) => Runner.Kill(target);
    }

    static class Movements
    {
        static Tween Of(UnityEngine.Object o, float time, Func<float> read, Action<float> write, float to)
        {
            float from = 0, end = to; var t = Tween.New(o, time);
            t.begin = () => { from = read(); end = t.relative ? from + to : to; };
            t.set = k => write(Mathf.LerpUnclamped(from, end, k)); return t;
        }
        static Tween Of(UnityEngine.Object o, float time, Func<Vector3> read, Action<Vector3> write, Vector3 to)
        {
            Vector3 from = default, end = to; var t = Tween.New(o, time);
            t.begin = () => { from = read(); end = t.relative ? from + to : to; };
            t.set = k => write(Vector3.LerpUnclamped(from, end, k)); return t;
        }
        internal static void DOKill(this Component c) => Tween.Kill(c);
        internal static Tween DOScale(this Transform t, float to, float time) => Of(t, time, () => t.localScale, v => t.localScale = v, Vector3.one * to);
        internal static Tween DOScaleY(this Transform t, float to, float time) => Of(t, time, () => t.localScale.y, v => { var s = t.localScale; s.y = v; t.localScale = s; }, to);
        internal static Tween DOAnchorPosX(this RectTransform t, float to, float time) => Of(t, time, () => t.anchoredPosition.x, v => t.anchoredPosition = new Vector2(v, t.anchoredPosition.y), to);
        internal static Tween DOAnchorPosY(this RectTransform t, float to, float time) => Of(t, time, () => t.anchoredPosition.y, v => t.anchoredPosition = new Vector2(t.anchoredPosition.x, v), to);
        internal static Tween DORotate(this Transform t, Vector3 to, float time, RotateMode mode = RotateMode.Fast) => Of(t, time, () => t.localEulerAngles, v => t.localEulerAngles = v, to);
        internal static Tween DOFillAmount(this Image i, float to, float time) => Of(i, time, () => i.fillAmount, v => i.fillAmount = v, to);
        internal static Tween DOFade(this Graphic g, float to, float time) => Of(g, time, () => g.color.a, v => { var c = g.color; c.a = v; g.color = c; }, to);
        internal static Tween DOColor(this Graphic g, Color to, float time)
        {
            Color from = default; var t = Tween.New(g, time);
            t.begin = () => from = g.color; t.set = k => g.color = Color.LerpUnclamped(from, to, k); return t;
        }
        // Out and back a few times, less each time.
        internal static Tween DOPunchScale(this Transform t, Vector3 by, float time)
        {
            Vector3 rest = default; var w = Tween.New(t, time); w.ease = Ease.Linear;
            w.begin = () => rest = t.localScale;
            w.set = k => t.localScale = rest + by * (k >= 1 ? 0 : Mathf.Sin(k * Mathf.PI * 5) * (1 - k)); return w;
        }
    }
}
