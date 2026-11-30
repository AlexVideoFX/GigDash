using GigDash.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace GigDash.VFX
{
    /// <summary>
    /// Pooled comic-arcade particle bursts, starbursts, dust puffs, and night motes using GigDash's Palette.
    /// </summary>
    public class ComicVfxPool : MonoBehaviour
    {
        public static ComicVfxPool Instance { get; private set; }

        ObjectPool<ParticleSystem> _burstPool;
        ParticleSystem _ambientMotes;
        Material _particleMat;

        void Awake()
        {
            Instance = this;
            var shader = Shader.Find("Sprites/Default");
            _particleMat = new Material(shader);

            _burstPool = new ObjectPool<ParticleSystem>(
                createFunc: CreateBurstSystem,
                actionOnGet: ps => ps.gameObject.SetActive(true),
                actionOnRelease: ps =>
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.gameObject.SetActive(false);
                },
                actionOnDestroy: ps => { if (ps != null) Destroy(ps.gameObject); },
                collectionCheck: false,
                defaultCapacity: 10,
                maxSize: 28
            );

            CreateAmbientMotes();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void EmitBurst(Vector3 worldPos, Color primaryColor, int count = 12, float speed = 4.2f, float size = 0.22f)
        {
            var ps = _burstPool.Get();
            ps.transform.position = worldPos;

            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(primaryColor, Palette.CreamText);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);

            ps.Emit(count);
            StartCoroutine(ReleaseAfter(ps, 0.75f));
        }

        public void EmitStarburst(Vector3 worldPos)
        {
            EmitBurst(worldPos, Palette.AccentGold, 18, 6.2f, 0.30f);
            EmitBurst(worldPos, Palette.MagentaHot, 10, 4.5f, 0.22f);
        }

        public void EmitSpeedLines(Vector3 worldPos)
        {
            EmitBurst(worldPos + Vector3.left * 0.4f, Palette.CyanBeat, 10, 5.5f, 0.18f);
        }

        public void EmitDust(Vector3 worldPos)
        {
            EmitBurst(worldPos, Palette.CreamText, 5, 2.2f, 0.16f);
        }

        public void EmitWinConfetti(Vector3 worldPos)
        {
            EmitBurst(worldPos, Palette.AccentGold, 24, 6.8f, 0.28f);
            EmitBurst(worldPos + Vector3.up * 0.4f, Palette.MagentaHot, 22, 6.2f, 0.26f);
            EmitBurst(worldPos + Vector3.right * 0.3f, Palette.CyanBeat, 20, 6.2f, 0.26f);
        }

        System.Collections.IEnumerator ReleaseAfter(ParticleSystem ps, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (ps != null) _burstPool.Release(ps);
        }

        ParticleSystem CreateBurstSystem()
        {
            var go = new GameObject("PooledComicBurst");
            go.transform.SetParent(transform);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.gravityModifier = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = Palette.AccentGold;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _particleMat;
            renderer.sortingOrder = 10;

            return ps;
        }

        void CreateAmbientMotes()
        {
            var go = new GameObject("AmbientNightMotes");
            go.transform.SetParent(transform);
            _ambientMotes = go.AddComponent<ParticleSystem>();
            _ambientMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ambientMotes.main;
            main.loop = true;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var moteColor = Palette.MagentaHot;
            moteColor.a = 0.42f;
            main.startColor = moteColor;

            var emission = _ambientMotes.emission;
            emission.rateOverTime = 6f;

            var shape = _ambientMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 7f, 1f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _particleMat;

            _ambientMotes.Play();
        }

        public void FollowX(float x)
        {
            if (_ambientMotes != null)
                _ambientMotes.transform.position = new Vector3(x + 3f, 2.5f, 1.5f);
        }
    }
}
