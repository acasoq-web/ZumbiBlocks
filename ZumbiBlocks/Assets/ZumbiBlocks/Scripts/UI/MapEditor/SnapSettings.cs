using UnityEngine;

namespace ZumbiBlocks.UI
{
    /// <summary>Steps in which objects move and turn.</summary>
    sealed class SnapSettings
    {
        /// <summary>Zero moves freely.</summary>
        public static readonly float[] Steps = { 0, .1f, .25f, .5f, 1, 2, 5 };
        public static readonly float[] Angles = { 0, 5, 15, 45, 90 };
        const float ScaleStep = .05f, Accuracy = .001f;

        public int StepIndex { get; set; } = 3;
        public int AngleIndex { get; set; } = 2;
        /// <summary>A key turns the steps off for as long as it is held.</summary>
        public bool IsPaused { get; set; }

        public float Step => IsPaused ? 0 : Steps[StepIndex];
        public float Angle => IsPaused ? 0 : Angles[AngleIndex];
        /// <summary>Distance between the lines of the grid.</summary>
        public float GridStep => Mathf.Max(1, Steps[StepIndex]);

        public float Length(float value) => To(value, Step);
        public float Degrees(float value) => To(value, Angle);
        public float Scale(float value) => To(value, IsPaused ? 0 : ScaleStep);

        /// <summary>Moves a point to the grid and keeps its height.</summary>
        public Vector3 Ground(Vector3 point) => new(Length(point.x), point.y, Length(point.z));

        static float To(float value, float step) => step > 0 ? Mathf.Round(value / step) * step : value;

        /// <summary>Removes differences that the file does not keep.</summary>
        public static Vector3 Tidy(Vector3 value) => new(To(value.x, Accuracy), To(value.y, Accuracy), To(value.z, Accuracy));
    }
}
