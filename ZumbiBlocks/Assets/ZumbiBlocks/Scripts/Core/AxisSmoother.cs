using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Turns a digital input into an axis that ramps up and falls back to zero over time.</summary>
    public struct AxisSmoother
    {
        readonly float rise, fall;

        public float Value { get; private set; }

        public AxisSmoother(float rise, float fall)
        {
            this.rise = rise;
            this.fall = fall;
            Value = 0;
        }

        public float Update(float target, float deltaTime)
        {
            // Reversing direction starts again from zero, so turning around is immediate.
            if (target != 0 && Value != 0 && Mathf.Sign(target) != Mathf.Sign(Value)) Value = 0;
            Value = Mathf.MoveTowards(Value, target, (target == 0 ? fall : rise) * deltaTime);
            return Value;
        }

        public void Reset() => Value = 0;
    }
}
