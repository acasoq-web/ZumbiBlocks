using System;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Time of day at one moment of the server clock, and how fast it passes from there.</summary>
    public struct DayClock : INetworkSerializeByMemcpy, IEquatable<DayClock>
    {
        public double moment;
        public float timeOfDay;
        /// <summary>Seconds that a whole day takes. Zero stops the clock.</summary>
        public float dayLength;

        public readonly float At(double now) => Mathf.Repeat(timeOfDay + (dayLength > 0 ? (float)((now - moment) / dayLength) : 0), 1);
        public readonly bool Equals(DayClock other) => moment == other.moment && timeOfDay == other.timeOfDay && dayLength == other.dayLength;
    }

    /// <summary>Moves the time of day, the sun, the ambient light and the sky. The server sets the clock for everyone.</summary>
    public class DayNightCycle : NetworkBehaviour
    {
        static readonly int Blend = Shader.PropertyToID("_Blend");

        public const float SunIntensity = .7f;
        public const float AmbientLevel = .15f;
        const float SunHeight = 45;
        const float HoursPerDay = 24;

        readonly NetworkVariable<DayClock> clock = new();

        [SerializeField] internal Light sun;
        [SerializeField] internal Material skyMaterial;

        Material sky;

        /// <summary>0 at night, 1 in full daylight.</summary>
        public static float Daylight { get; private set; } = 1;

        /// <summary>Part of the light that makes characters easier to see.</summary>
        public static float Visibility => .5f + Daylight / 2;

        public static DayNightCycle Instance { get; private set; }

        /// <summary>Part of the day that has passed, from 0 to 1. Midnight is 0.</summary>
        public float TimeOfDay => IsSpawned ? clock.Value.At(NetworkManager.ServerTime.Time) : GameContent.Active.Match.startTime;

        /// <summary>Uses the clock of a map. Only the server can do this.</summary>
        /// <param name="hour">Time at the start of the match, from 0 to 24. Negative uses the time of the game.</param>
        /// <param name="stays">The time does not pass.</param>
        public void UseClock(float hour, bool stays) =>
            SetClock(hour >= 0 ? hour / HoursPerDay : GameContent.Active.Match.startTime, stays ? 0 : GameContent.Active.Match.dayLength);

        /// <summary>Changes the time for every player. Only the server can do this.</summary>
        /// <param name="timeOfDay">Part of the day that has passed, from 0 to 1.</param>
        /// <param name="dayLength">Seconds that a whole day takes. Zero stops the clock.</param>
        public void SetClock(float timeOfDay, float dayLength)
        {
            clock.Value = new DayClock { moment = NetworkManager.ServerTime.Time, timeOfDay = timeOfDay, dayLength = dayLength };
            Apply();
        }

        void Awake()
        {
            Instance = this;
            sky = new Material(skyMaterial);
            RenderSettings.skybox = sky;
            Apply();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            var map = GameSession.Instance.Map;
            UseClock(map?.hour ?? -1, map is { hourStays: true });
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            Destroy(sky);
            if (Instance == this) Instance = null;
        }

        void Update() => Apply();

        void LateUpdate()
        {
            if (GameCamera.Current != null) TurnSun(sun, GameCamera.Current);
        }

        /// <summary>The sun always shines from behind the viewer, so the surfaces in front of the camera are readable.</summary>
        public static void TurnSun(Light sun, Camera viewer) => sun.transform.rotation = Quaternion.Euler(SunHeight, viewer.transform.eulerAngles.y, 0);

        void Apply() => Show(GameContent.Active.Match.daylight.Evaluate(TimeOfDay), sun, sky);

        /// <summary>Lights the scene for a level of daylight from 0 to 1.</summary>
        public static void Show(float daylight, Light sun, Material sky)
        {
            Daylight = Mathf.Clamp01(daylight);
            sun.intensity = SunIntensity * Daylight;
            RenderSettings.ambientLight = Color.white * (AmbientLevel * Daylight);
            sky.SetFloat(Blend, Daylight);
        }
    }
}
