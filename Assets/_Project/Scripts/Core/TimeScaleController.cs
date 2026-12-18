using UnityEngine;

namespace ArknightsPlinko.Core
{
    public sealed class TimeScaleController
    {
        public const float BaseFixedDeltaTime = 0.02f;
        public const float BaseMaxDeltaTime = 0.06f;

        public float CurrentScale { get; private set; } = 1f;

        public void SetScale(float scale)
        {
            float clamped = Mathf.Clamp(scale, 0f, 4f);
            CurrentScale = clamped;
            Time.timeScale = clamped;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
            Time.maximumDeltaTime = BaseMaxDeltaTime * Mathf.Max(1f, clamped);
        }

        public void Reset()
        {
            SetScale(1f);
        }

        public static void ResetGlobalTime()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
            Time.maximumDeltaTime = BaseMaxDeltaTime;
        }
    }
}
