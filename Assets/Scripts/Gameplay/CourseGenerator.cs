using System.Collections.Generic;
using GigDash.Core;
using UnityEngine;

namespace GigDash.Gameplay
{
    /// <summary>
    /// Builds the 32-bar (128-beat) Scott Pilgrim twilight rooftop course, obstacles, cyan beat-arcs,
    /// parallax skyline, magenta moon, and the DJ Booth finish stage.
    /// </summary>
    public class CourseGenerator : MonoBehaviour
    {
        public float unitsPerBeat = 3.8f;
        public int finishBeat = 120;

        Material _rooftopMat;
        Material _speakerMat;
        Material _magentaMat;
        Material _cyanMat;
        Material _goldMat;
        Material _skylineMat;
        Material _signMat;

        Transform _parallaxLayer;
        readonly List<ObstacleTrigger> _spawnedObstacles = new();

        public IReadOnlyList<ObstacleTrigger> SpawnedObstacles => _spawnedObstacles;
        public float FinishWorldX => finishBeat * unitsPerBeat;

        public List<ObstacleTrigger> BuildCourse()
        {
            ClearExisting();
            EnsureMaterials();

            var root = new GameObject("GeneratedCourse");
            root.transform.SetParent(transform);

            BuildBackdrop(root.transform);

            // Chasms sit on specific beat spans so rooftops are cleanly segmented
            var gapBeats = new List<(float startBeat, float endBeat)>
            {
                (15.2f, 18.0f),
                (39.2f, 42.2f),
                (63.2f, 66.4f),
                (87.2f, 90.4f),
                (107.2f, 110.2f),
            };

            BuildRooftopSegments(root.transform, gapBeats);

            // Hand-charted musical obstacle sequence aligned cleanly to 4/4 phrasing
            SpawnSpeakerVault(root.transform, 8f, perfectArc: false);
            SpawnLeapGap(root.transform, 15.2f, 2.8f, 2.1f);
            SpawnSignSlide(root.transform, 24f);
            SpawnSpeakerVault(root.transform, 31f, perfectArc: true);
            SpawnWallKick(root.transform, 35f);
            SpawnLeapGap(root.transform, 39.2f, 3.0f, 2.2f);

            SpawnSpeakerVault(root.transform, 48f, false);
            SpawnSignSlide(root.transform, 52f);
            SpawnSpeakerVault(root.transform, 56f, true);
            SpawnLeapGap(root.transform, 63.2f, 3.2f, 2.3f);

            SpawnWallKick(root.transform, 72f);
            SpawnSignSlide(root.transform, 77f);
            SpawnSpeakerVault(root.transform, 81f, true);
            SpawnLeapGap(root.transform, 87.2f, 3.2f, 2.3f);

            SpawnSpeakerVault(root.transform, 96f, false);
            SpawnSpeakerVault(root.transform, 100f, true);
            SpawnWallKick(root.transform, 103f);
            SpawnLeapGap(root.transform, 107.2f, 3.0f, 2.2f);

            BuildDjFinishBooth(root.transform, finishBeat);

            return new List<ObstacleTrigger>(_spawnedObstacles);
        }

        void ClearExisting()
        {
            _spawnedObstacles.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyImmediate(transform.GetChild(i).gameObject);
        }

        void EnsureMaterials()
        {
            var toon = Shader.Find("GigDash/ScottPilgrimToon");
            _rooftopMat = MakeToonMat("Course_Rooftop", toon, Palette.RooftopBrick, 2.0f);
            _speakerMat = MakeToonMat("Course_Speaker", toon, Palette.PropSteel, 2.5f);
            _magentaMat = MakeToonMat("Course_Magenta", toon, Palette.MagentaHot, 2.0f);
            _cyanMat = MakeToonMat("Course_Cyan", toon, Palette.CyanBeat, 2.0f);
            _goldMat = MakeToonMat("Course_Gold", toon, Palette.AccentGold, 2.0f);
            _skylineMat = MakeToonMat("Course_Skyline", toon, Palette.SkylineSilhouette, 0f);
            _signMat = MakeToonMat("Course_Sign", toon, Palette.NightIndigo, 2.5f);
        }

        Material MakeToonMat(string matName, Shader shader, Color baseColor, float outline)
        {
            var m = new Material(shader) { name = matName };
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_ShadowTint", Palette.ShadowTint);
            m.SetColor("_RimColor", Palette.AccentGold);
            m.SetColor("_OutlineColor", Palette.InkOutline);
            m.SetFloat("_OutlineWidth", outline);
            return m;
        }

        void BuildBackdrop(Transform parent)
        {
            _parallaxLayer = new GameObject("ParallaxSkyline").transform;
            _parallaxLayer.SetParent(parent);

            // Big hot-magenta moon from the gigDash banner
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "MagentaMoon";
            moon.transform.SetParent(_parallaxLayer);
            moon.transform.position = new Vector3(12f, 5.2f, 24f);
            moon.transform.localScale = new Vector3(4.5f, 4.5f, 0.2f);
            DestroyImmediate(moon.GetComponent<Collider>());
            moon.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            // Layered dark skyline buildings with warm glowing windows
            float cursorX = -16f;
            var rng = new System.Random(2026);
            for (int i = 0; i < 42; i++)
            {
                float w = rng.Next(4, 8);
                float h = rng.Next(4, 8);
                float z = i % 2 == 0 ? 14f : 18f;

                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bldg.name = $"SkylineBldg_{i}";
                bldg.transform.SetParent(_parallaxLayer);
                bldg.transform.position = new Vector3(cursorX, h * 0.5f - 3.6f, z);
                bldg.transform.localScale = new Vector3(w, h, 1f);
                DestroyImmediate(bldg.GetComponent<Collider>());
                bldg.GetComponent<Renderer>().sharedMaterial = _skylineMat;

                // Crisp small lit pixel windows (2x2 grid)
                for (int wx = 0; wx < 2; wx++)
                {
                    for (int wy = 0; wy < 2; wy++)
                    {
                        if ((i + wx + wy) % 3 == 0) continue;
                        var win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        win.name = "WindowGlow";
                        win.transform.SetParent(bldg.transform);
                        win.transform.localPosition = new Vector3(wx == 0 ? -0.18f : 0.18f, 0.24f - wy * 0.20f, -0.52f);
                        win.transform.localScale = new Vector3(0.06f, 0.05f, 0.05f);
                        DestroyImmediate(win.GetComponent<Collider>());
                        win.GetComponent<Renderer>().sharedMaterial = _goldMat;
                    }
                }

                cursorX += w * 0.92f + 1.2f;
            }
        }

        void BuildRooftopSegments(Transform parent, List<(float startBeat, float endBeat)> gaps)
        {
            float currentBeat = -4f;
            int segIndex = 0;
            foreach (var gap in gaps)
            {
                CreateRooftopSegment(parent, segIndex++, currentBeat, gap.startBeat);
                currentBeat = gap.endBeat;
            }
            CreateRooftopSegment(parent, segIndex, currentBeat, finishBeat + 12f);
        }

        void CreateRooftopSegment(Transform parent, int index, float startBeat, float endBeat)
        {
            float startX = startBeat * unitsPerBeat;
            float endX = endBeat * unitsPerBeat;
            float width = Mathf.Max(2f, endX - startX);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = $"RooftopSegment_{index}";
            floor.transform.SetParent(parent);
            floor.transform.position = new Vector3((startX + endX) * 0.5f, -1.5f, 0f);
            floor.transform.localScale = new Vector3(width, 3f, 3.4f);
            floor.GetComponent<Renderer>().sharedMaterial = _rooftopMat;

            // Brick parapet trim strip along top edge
            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "RooftopTrim";
            trim.transform.SetParent(floor.transform);
            trim.transform.localPosition = new Vector3(0f, 0.47f, 0f);
            trim.transform.localScale = new Vector3(1f, 0.08f, 1.04f);
            DestroyImmediate(trim.GetComponent<Collider>());
            trim.GetComponent<Renderer>().sharedMaterial = _signMat;
        }

        void SpawnSpeakerVault(Transform parent, float beat, bool perfectArc)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"SpeakerStack_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, 0f, 0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "SpeakerBox";
            body.transform.SetParent(root.transform);
            body.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            body.transform.localScale = new Vector3(1.1f, 1.2f, 1.1f);
            body.GetComponent<Renderer>().sharedMaterial = _speakerMat;
            body.AddComponent<BeatSpeakerPulse>();

            // Dual magenta speaker cones matching the gigDash banner
            for (int c = 0; c < 2; c++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = $"SpeakerCone_{c}";
                cone.transform.SetParent(body.transform);
                cone.transform.localPosition = new Vector3(0f, c == 0 ? 0.22f : -0.22f, -0.52f);
                cone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                cone.transform.localScale = new Vector3(0.52f, 0.06f, 0.52f);
                DestroyImmediate(cone.GetComponent<Collider>());
                cone.GetComponent<Renderer>().sharedMaterial = _magentaMat;
            }

            var trigger = AttachTrigger(root, ParkourMoveType.VaultSpeaker, beat, 1.4f, 1.9f, Palette.CyanBeat);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat, beat + 1.4f, 2.0f, perfectArc ? 3 : 2);
        }

        void SpawnLeapGap(Transform parent, float startBeat, float gapBeats, float height)
        {
            float x = startBeat * unitsPerBeat;
            var root = new GameObject($"GapEdge_{startBeat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, 0f, 0f);

            var trigger = AttachTrigger(root, ParkourMoveType.LeapGap, startBeat, gapBeats, height, Palette.CyanBeat);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, startBeat + 0.2f, startBeat + gapBeats - 0.2f, height + 0.35f, 3);
        }

        void SpawnSignSlide(Transform parent, float beat)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"NeonSignSlide_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, 0f, 0f);

            // Overhead neon sign hanging above slide clearance (y = 1.6 to 2.8)
            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "OverheadNeonSign";
            sign.transform.SetParent(root.transform);
            sign.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            sign.transform.localScale = new Vector3(2.2f, 1.1f, 0.9f);
            sign.GetComponent<Renderer>().sharedMaterial = _signMat;

            var neonBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            neonBar.name = "NeonStrip";
            neonBar.transform.SetParent(sign.transform);
            neonBar.transform.localPosition = new Vector3(0f, -0.35f, -0.52f);
            neonBar.transform.localScale = new Vector3(0.92f, 0.16f, 0.08f);
            DestroyImmediate(neonBar.GetComponent<Collider>());
            neonBar.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            var trigger = AttachTrigger(root, ParkourMoveType.SlideSign, beat, 1.0f, 0f, Palette.MagentaHot);
            _spawnedObstacles.Add(trigger);

            // Low-profile cyan beat diamond right under the sign
            SpawnDiamond(parent, new Vector3(x, 0.55f, 0f));
        }

        void SpawnWallKick(Transform parent, float beat)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"BillboardWallKick_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, 0f, 0f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = "AngledTruss";
            pole.transform.SetParent(root.transform);
            pole.transform.localPosition = new Vector3(0.25f, 1.4f, 0f);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            pole.transform.localScale = new Vector3(0.32f, 3.0f, 0.9f);
            pole.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "BillboardPanel";
            board.transform.SetParent(root.transform);
            board.transform.localPosition = new Vector3(0.75f, 3.2f, 0.2f);
            board.transform.localScale = new Vector3(1.8f, 1.2f, 0.4f);
            board.GetComponent<Renderer>().sharedMaterial = _goldMat;

            var trigger = AttachTrigger(root, ParkourMoveType.WallKick, beat, 1.6f, 2.6f, Palette.AccentGold);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat + 0.15f, beat + 1.55f, 2.7f, 3);
        }

        ObstacleTrigger AttachTrigger(GameObject root, ParkourMoveType moveType, float targetBeat, float arcBeats, float arcHeight, Color cueColor)
        {
            var trig = root.AddComponent<ObstacleTrigger>();
            trig.moveType = moveType;
            trig.targetBeat = targetBeat;
            trig.arcDurationBeats = arcBeats;
            trig.arcHeight = arcHeight;

            // Ground beat-target strip ahead of obstacle for clear visual timing
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "BeatCueMarker";
            marker.transform.SetParent(root.transform);
            marker.transform.localPosition = new Vector3(0f, 0.04f, -0.7f);
            marker.transform.localScale = new Vector3(1.0f, 0.08f, 0.8f);
            DestroyImmediate(marker.GetComponent<Collider>());
            var rend = marker.GetComponent<Renderer>();
            rend.sharedMaterial = MakeToonMat("CueMat", Shader.Find("GigDash/ScottPilgrimToon"), cueColor, 1.5f);

            trig.beatMarkerRenderer = rend;
            trig.beatRingTransform = marker.transform;
            return trig;
        }

        void SpawnDiamondArc(Transform parent, float startBeat, float endBeat, float peakHeight, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (i + 1f) / (count + 1f);
                float b = Mathf.Lerp(startBeat, endBeat, t);
                float y = 4f * peakHeight * t * (1f - t) + 0.5f;
                SpawnDiamond(parent, new Vector3(b * unitsPerBeat, y, 0f));
            }
        }

        void SpawnDiamond(Transform parent, Vector3 worldPos)
        {
            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gem.name = "BeatDiamond";
            gem.transform.SetParent(parent);
            gem.transform.position = worldPos;
            gem.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
            gem.transform.localScale = Vector3.one * 0.42f;
            gem.GetComponent<Renderer>().sharedMaterial = _cyanMat;

            var col = gem.GetComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = Vector3.one * 1.5f;

            gem.AddComponent<BeatDiamond>();
        }

        void BuildDjFinishBooth(Transform parent, float beat)
        {
            float x = beat * unitsPerBeat;
            var booth = new GameObject("DJBoothFinish");
            booth.transform.SetParent(parent);
            booth.transform.position = new Vector3(x, 0f, 0f);

            // Stage desk + turntables
            var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "TurntableDesk";
            desk.transform.SetParent(booth.transform);
            desk.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            desk.transform.localScale = new Vector3(2.8f, 1.3f, 1.8f);
            desk.GetComponent<Renderer>().sharedMaterial = _signMat;

            // Twin glowing magenta decks
            for (int d = -1; d <= 1; d += 2)
            {
                var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                deck.name = "TurntableDeck";
                deck.transform.SetParent(desk.transform);
                deck.transform.localPosition = new Vector3(d * 0.28f, 0.53f, 0f);
                deck.transform.localScale = new Vector3(0.32f, 0.05f, 0.48f);
                DestroyImmediate(deck.GetComponent<Collider>());
                deck.GetComponent<Renderer>().sharedMaterial = _magentaMat;
            }

            // Pirate radio tower & glowing gold beacon behind the booth
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "PirateRadioTower";
            tower.transform.SetParent(booth.transform);
            tower.transform.localPosition = new Vector3(2.2f, 3.0f, 1.2f);
            tower.transform.localScale = new Vector3(0.45f, 6.0f, 0.45f);
            DestroyImmediate(tower.GetComponent<Collider>());
            tower.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "TowerBeacon";
            beacon.transform.SetParent(tower.transform);
            beacon.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            beacon.transform.localScale = new Vector3(1.4f, 0.14f, 1.4f);
            DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<Renderer>().sharedMaterial = _goldMat;
            beacon.AddComponent<BeatSpeakerPulse>();

            // Finish trigger volume
            var finishTrig = booth.AddComponent<BoxCollider>();
            finishTrig.isTrigger = true;
            finishTrig.center = new Vector3(0f, 1.5f, 0f);
            finishTrig.size = new Vector3(2.2f, 4.0f, 2.5f);
            booth.AddComponent<DJFinishTrigger>();
        }

        public void UpdateParallax(float cameraX)
        {
            if (_parallaxLayer != null)
                _parallaxLayer.position = new Vector3(cameraX * 0.65f, 0f, 0f);
        }
    }

    public class DJFinishTrigger : MonoBehaviour
    {
        bool _triggered;

        void OnTriggerEnter(Collider other)
        {
            if (_triggered) return;
            if (other.GetComponentInParent<CourierController>() == null) return;
            _triggered = true;
            GameManager.Instance?.WinRun();
        }
    }
}
