using GigDash.Audio;
using GigDash.Core;
using GigDash.VFX;
using UnityEngine;

namespace GigDash.Gameplay
{
    /// <summary>
    /// Cyan beat-arc diamond pickup placed along ideal parkour jump trajectories.
    /// </summary>
    public class BeatDiamond : MonoBehaviour
    {
        public int scoreValue = 50;
        bool _collected;
        Vector3 _basePos;

        void Start()
        {
            _basePos = transform.localPosition;
        }

        void Update()
        {
            if (_collected) return;
            transform.Rotate(0f, 150f * Time.deltaTime, 0f, Space.World);
            float bob = Mathf.Sin(Time.time * 4.5f + _basePos.x) * 0.08f;
            transform.localPosition = _basePos + Vector3.up * bob;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_collected) return;
            if (other.GetComponentInParent<CourierController>() == null) return;

            _collected = true;
            GameManager.Instance?.CollectBeatDiamond(scoreValue, transform.position);
            BeatConductor.Instance?.PlayPickupBlip();
            ComicVfxPool.Instance?.EmitBurst(transform.position, Palette.CyanBeat, 10, 3.6f, 0.20f);
            gameObject.SetActive(false);
        }
    }
}
