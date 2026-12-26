using System;
using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Moves every bullet in flight and draws its tracer. Bullets are plain data, so firing creates no objects.
    /// Only bullets of the local player report what they hit; the others are visual.
    /// </summary>
    public class BulletSystem : SceneEffects
    {
        struct Bullet
        {
            public Vector3 position, direction;
            public float speed, age;
            public Action<RaycastHit> hit;
        }

        const float Lifetime = 3.5f;
        /// <summary>Every check starts this far behind a projectile, to find targets that moved onto it since the last frame.</summary>
        public const float LookBack = .3f;
        const float TracerTime = .05f;
        const float TracerWidth = .1f;

        static BulletSystem instance;

        [SerializeField] internal Material tracerMaterial;

        readonly List<Bullet> bullets = new();
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();
        Mesh mesh;

        void Awake()
        {
            instance = this;
            mesh = new Mesh { name = "Tracers" };
            mesh.MarkDynamic();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            Destroy(mesh);
        }

        /// <summary>Starts a bullet. <paramref name="hit"/> is called at the first impact, or left null for visual bullets.</summary>
        public static void Fire(Vector3 origin, Vector3 direction, float speed, Action<RaycastHit> hit = null)
        {
            if (instance != null)
                instance.bullets.Add(new Bullet { position = origin, direction = direction, speed = speed, hit = hit });
        }

        protected override void Clear() => bullets.Clear();

        void Update()
        {
            for (var i = bullets.Count - 1; i >= 0; i--)
            {
                var bullet = bullets[i];
                var step = bullet.speed * Time.deltaTime;
                var back = Mathf.Min(LookBack, bullet.speed * bullet.age);
                if (Physics.Raycast(bullet.position - bullet.direction * back, bullet.direction, out var hit, step + back, GameLayers.ShotMask, QueryTriggerInteraction.Ignore))
                {
                    ShowImpact(hit);
                    bullet.hit?.Invoke(hit);
                    bullets.RemoveAt(i);
                    continue;
                }
                bullet.position += bullet.direction * step;
                bullet.age += Time.deltaTime;
                if (bullet.age > Lifetime) bullets.RemoveAt(i);
                else bullets[i] = bullet;
            }
        }

        static void ShowImpact(RaycastHit hit) =>
            EffectPlayer.Play(Surface.EffectFor(hit), hit.point, Quaternion.LookRotation(hit.normal));

        void LateUpdate()
        {
            var view = GameCamera.Current;
            if (bullets.Count == 0 || view == null) return;
            vertices.Clear();
            uvs.Clear();
            triangles.Clear();
            var eye = view.transform.position;
            foreach (var bullet in bullets)
            {
                var length = bullet.speed * Mathf.Min(TracerTime, bullet.age);
                if (length <= 0) continue;
                var tail = bullet.position - bullet.direction * length;
                var side = Vector3.Cross(bullet.direction, (bullet.position - eye).normalized).normalized * TracerWidth;
                var first = vertices.Count;
                vertices.Add(tail - side);
                vertices.Add(tail + side);
                vertices.Add(bullet.position + side);
                vertices.Add(bullet.position - side);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(0, 1));
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }
            if (vertices.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            Graphics.RenderMesh(new RenderParams(tracerMaterial), mesh, 0, Matrix4x4.identity);
        }
    }
}
