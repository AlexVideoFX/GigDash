using System.Collections.Generic;
using GigDash.Core;
using UnityEngine;

namespace GigDash.Gameplay
{
    /// <summary>
    /// Builds the 32-bar (120-beat) Scott Pilgrim twilight rooftop course:
    /// brick rooftops, 2-layer parallax city skyline, festoon string lights,
    /// thumping speaker stacks, neon signs, billboard trusses, and the DJ Booth tent finale.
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
        Material _skylineMidMat;
        Material _skylineFarMat;
        Material _signMat;
        Material _creamMat;
        Material _moonMat;

        Transform _farParallax;
        Transform _midParallax;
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

            var gapBeats = new List<(float startBeat, float endBeat)>
            {
                (15.2f, 18.0f),
                (39.2f, 42.2f),
                (63.2f, 66.2f),
                (85.2f, 88.2f),
                (107.2f, 110.2f),
            };

            BuildRooftopSegments(root.transform, gapBeats);
            BuildFestoonLights(root.transform);

            // Intro
            SpawnSpeakerVault(root.transform, 8f, perfectArc: false);

            // Verse 1 (4-beat groove)
            SpawnLeapGap(root.transform, 15.2f, 2.8f, 2.15f);
            SpawnSpeakerVault(root.transform, 20f, perfectArc: true);
            SpawnSignSlide(root.transform, 24f);
            SpawnSpeakerVault(root.transform, 28f, perfectArc: false);
            SpawnWallKick(root.transform, 32f);

            // Pre-Chorus (2-beat doubles)
            SpawnSpeakerVault(root.transform, 36.5f, perfectArc: true);
            SpawnLeapGap(root.transform, 39.2f, 3.0f, 2.25f);
            SpawnSpeakerVault(root.transform, 45f, perfectArc: false);
            SpawnSpeakerVault(root.transform, 47.5f, perfectArc: true);

            // Chorus Drop
            SpawnSignSlide(root.transform, 52f);
            SpawnWallKick(root.transform, 56f);
            SpawnSpeakerVault(root.transform, 60f, perfectArc: true);
            SpawnLeapGap(root.transform, 63.2f, 3.0f, 2.3f);
            SpawnSpeakerVault(root.transform, 69f, perfectArc: false);
            SpawnSignSlide(root.transform, 73f);
            SpawnWallKick(root.transform, 77f);
            SpawnSpeakerVault(root.transform, 81f, perfectArc: true);
            SpawnLeapGap(root.transform, 85.2f, 3.0f, 2.3f);

            // Bridge & Finale Dash
            SpawnSpeakerVault(root.transform, 92f, perfectArc: false);
            SpawnSpeakerVault(root.transform, 95f, perfectArc: true);
            SpawnSignSlide(root.transform, 99f);
            SpawnWallKick(root.transform, 103f);
            SpawnLeapGap(root.transform, 107.2f, 3.0f, 2.35f);
            SpawnSpeakerVault(root.transform, 113f, perfectArc: true);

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
            var brick = Shader.Find("GigDash/RooftopBrick");

            _rooftopMat = new Material(brick) { name = "Course_RooftopBrick" };
            _rooftopMat.SetColor("_BaseColor", Palette.RooftopBrick);
            _rooftopMat.SetColor("_AltBrickColor", Palette.SkyHorizon * 0.9f);
            _rooftopMat.SetColor("_MortarColor", Palette.NightIndigo);
            _rooftopMat.SetVector("_BrickScale", new Vector4(1.4f, 2.6f, 0f, 0f));
            _rooftopMat.SetColor("_OutlineColor", Palette.InkOutline);
            _rooftopMat.SetFloat("_OutlineWidth", 2.0f);

            _speakerMat = MakeToonMat("Course_Speaker", toon, Palette.PropSteel, 2.5f, Color.black);
            _magentaMat = MakeToonMat("Course_Magenta", toon, Palette.MagentaHot, 2.0f, Palette.MagentaHot * 0.45f);
            _cyanMat = MakeToonMat("Course_Cyan", toon, Palette.CyanBeat, 2.0f, Palette.CyanBeat * 0.55f);
            _goldMat = MakeToonMat("Course_Gold", toon, Palette.AccentGold, 2.0f, Palette.AccentGold * 0.40f);
            _skylineMidMat = MakeToonMat("Course_SkylineMid", toon, Palette.SkylineSilhouette, 1.0f, Color.black);
            _skylineFarMat = MakeToonMat("Course_SkylineFar", toon, Palette.NightIndigo * 0.92f, 0f, Color.black);
            _signMat = MakeToonMat("Course_Sign", toon, Palette.NightIndigo, 2.5f, Color.black);
            _creamMat = MakeToonMat("Course_Cream", toon, Palette.CreamText, 2.0f, Palette.CreamText * 0.25f);
            _moonMat = MakeToonMat("Course_Moon", toon, Palette.MagentaHot, 2.0f, Palette.MagentaHot * 0.65f);
        }

        Material MakeToonMat(string matName, Shader shader, Color baseColor, float outline, Color emission)
        {
            var m = new Material(shader) { name = matName };
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_ShadowTint", Palette.ShadowTint);
            m.SetColor("_RimColor", Palette.AccentGold);
            m.SetColor("_EmissionColor", emission);
            m.SetColor("_OutlineColor", Palette.InkOutline);
            m.SetFloat("_OutlineWidth", outline);
            return m;
        }

        void BuildBackdrop(Transform parent)
        {
            _farParallax = new GameObject("FarParallaxSkyline").transform;
            _farParallax.SetParent(parent);

            _midParallax = new GameObject("MidParallaxSkyline").transform;
            _midParallax.SetParent(parent);

            // Glowing hot-magenta moon
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "MagentaMoon";
            moon.transform.SetParent(_farParallax);
            moon.transform.position = new Vector3(11f, 5.1f, 28f);
            moon.transform.localScale = new Vector3(4.2f, 4.2f, 0.2f);
            DestroyImmediate(moon.GetComponent<Collider>());
            moon.GetComponent<Renderer>().sharedMaterial = _moonMat;

            var rng = new System.Random(2026);

            // Far silhouette towers
            float farX = -18f;
            for (int i = 0; i < 34; i++)
            {
                float w = rng.Next(4, 8);
                float h = rng.Next(5, 10);
                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bldg.name = $"FarSkyline_{i}";
                bldg.transform.SetParent(_farParallax);
                bldg.transform.position = new Vector3(farX, h * 0.5f - 3.6f, 22f);
                bldg.transform.localScale = new Vector3(w, h, 1f);
                DestroyImmediate(bldg.GetComponent<Collider>());
                bldg.GetComponent<Renderer>().sharedMaterial = _skylineFarMat;

                if (i % 3 == 0)
                {
                    var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spire.name = "Antenna";
                    spire.transform.SetParent(bldg.transform);
                    spire.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                    spire.transform.localScale = new Vector3(0.06f, 0.25f, 0.2f);
                    DestroyImmediate(spire.GetComponent<Collider>());
                    spire.GetComponent<Renderer>().sharedMaterial = _skylineFarMat;
                }
                farX += w * 0.9f + 0.8f;
            }

            // Midground buildings with crisp 2x3 lit windows & rooftop props
            float midX = -14f;
            for (int i = 0; i < 38; i++)
            {
                float w = rng.Next(4, 7);
                float h = rng.Next(4, 7);
                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bldg.name = $"MidSkyline_{i}";
                bldg.transform.SetParent(_midParallax);
                bldg.transform.position = new Vector3(midX, h * 0.5f - 3.4f, 13f);
                bldg.transform.localScale = new Vector3(w, h, 1f);
                DestroyImmediate(bldg.GetComponent<Collider>());
                bldg.GetComponent<Renderer>().sharedMaterial = _skylineMidMat;

                for (int wx = 0; wx < 2; wx++)
                {
                    for (int wy = 0; wy < 3; wy++)
                    {
                        if ((i + wx * 2 + wy) % 3 == 0) continue;
                        var win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        win.name = "WindowGlow";
                        win.transform.SetParent(bldg.transform);
                        win.transform.localPosition = new Vector3(wx == 0 ? -0.20f : 0.20f, 0.26f - wy * 0.16f, -0.52f);
                        win.transform.localScale = new Vector3(0.06f, 0.05f, 0.05f);
                        DestroyImmediate(win.GetComponent<Collider>());
                        win.GetComponent<Renderer>().sharedMaterial = (i + wy) % 5 == 0 ? _cyanMat : _goldMat;
                    }
                }

                midX += w + 1.4f;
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
            CreateRooftopSegment(parent, segIndex, currentBeat, finishBeat + 14f);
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
            floor.transform.localScale = new Vector3(width, 3f, 3.6f);
            floor.GetComponent<Renderer>().sharedMaterial = _rooftopMat;

            // Dark parapet coping along rooftop top edge
            var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.name = "RooftopTrim";
            trim.transform.SetParent(floor.transform);
            trim.transform.localPosition = new Vector3(0f, 0.485f, 0f);
            trim.transform.localScale = new Vector3(1f, 0.06f, 1.04f);
            DestroyImmediate(trim.GetComponent<Collider>());
            trim.GetComponent<Renderer>().sharedMaterial = _signMat;

            // Background rooftop AC units / vents so rooftops look lived-in
            for (float b = startBeat + 3f; b < endBeat - 3f; b += 11f)
            {
                var vent = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vent.name = "RooftopACUnit";
                vent.transform.SetParent(parent);
                vent.transform.position = new Vector3(b * unitsPerBeat, 0.45f, 2.2f);
                vent.transform.localScale = new Vector3(1.4f, 0.9f, 0.9f);
                DestroyImmediate(vent.GetComponent<Collider>());
                vent.GetComponent<Renderer>().sharedMaterial = _speakerMat;
            }
        }

        void BuildFestoonLights(Transform parent)
        {
            var lightsRoot = new GameObject("FestoonLights");
            lightsRoot.transform.SetParent(parent);

            for (float beat = 4f; beat < finishBeat - 4f; beat += 14f)
            {
                float x = beat * unitsPerBeat;
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pole.name = $"LightPole_{beat}";
                pole.transform.SetParent(lightsRoot.transform);
                pole.transform.position = new Vector3(x, 1.8f, 1.9f);
                pole.transform.localScale = new Vector3(0.14f, 3.6f, 0.14f);
                DestroyImmediate(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = _signMat;

                // String of 4 glowing festoon bulbs arcing toward next pole
                for (int k = 1; k <= 4; k++)
                {
                    float t = k / 5f;
                    float bx = x + t * (7f * unitsPerBeat);
                    float sag = Mathf.Sin(t * Mathf.PI) * 0.55f;
                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bulb.name = "FestoonBulb";
                    bulb.transform.SetParent(lightsRoot.transform);
                    bulb.transform.position = new Vector3(bx, 3.55f - sag, 1.9f);
                    bulb.transform.localScale = Vector3.one * 0.22f;
                    DestroyImmediate(bulb.GetComponent<Collider>());
                    bulb.GetComponent<Renderer>().sharedMaterial = (k % 2 == 0) ? _magentaMat : _goldMat;
                }
            }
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
            body.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            body.transform.localScale = new Vector3(1.15f, 1.3f, 1.15f);
            body.GetComponent<Renderer>().sharedMaterial = _speakerMat;
            body.AddComponent<BeatSpeakerPulse>();

            // Top mini amp head
            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "AmpHead";
            head.transform.SetParent(body.transform);
            head.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            head.transform.localScale = new Vector3(0.86f, 0.22f, 0.86f);
            DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = _signMat;

            // Dual glowing magenta speaker cones
            for (int c = 0; c < 2; c++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cone.name = $"SpeakerCone_{c}";
                cone.transform.SetParent(body.transform);
                cone.transform.localPosition = new Vector3(0f, c == 0 ? 0.22f : -0.22f, -0.52f);
                cone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                cone.transform.localScale = new Vector3(0.54f, 0.06f, 0.54f);
                DestroyImmediate(cone.GetComponent<Collider>());
                cone.GetComponent<Renderer>().sharedMaterial = _magentaMat;
            }

            // Glowing cyan VU strip on left side
            var vu = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vu.name = "VUMeter";
            vu.transform.SetParent(body.transform);
            vu.transform.localPosition = new Vector3(-0.52f, 0f, -0.25f);
            vu.transform.localScale = new Vector3(0.06f, 0.72f, 0.14f);
            DestroyImmediate(vu.GetComponent<Collider>());
            vu.GetComponent<Renderer>().sharedMaterial = _cyanMat;

            var trigger = AttachTrigger(root, ParkourMoveType.VaultSpeaker, beat, 1.4f, 1.95f, Palette.CyanBeat);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat, beat + 1.4f, 2.05f, perfectArc ? 3 : 2);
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

            // Overhead steel frame + glowing neon marquee
            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "OverheadNeonSign";
            sign.transform.SetParent(root.transform);
            sign.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            sign.transform.localScale = new Vector3(2.4f, 1.15f, 0.9f);
            sign.GetComponent<Renderer>().sharedMaterial = _signMat;

            var neonTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            neonTop.name = "NeonTop";
            neonTop.transform.SetParent(sign.transform);
            neonTop.transform.localPosition = new Vector3(0f, 0.32f, -0.52f);
            neonTop.transform.localScale = new Vector3(0.88f, 0.16f, 0.08f);
            DestroyImmediate(neonTop.GetComponent<Collider>());
            neonTop.GetComponent<Renderer>().sharedMaterial = _cyanMat;

            var neonBot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            neonBot.name = "NeonBot";
            neonBot.transform.SetParent(sign.transform);
            neonBot.transform.localPosition = new Vector3(0f, -0.32f, -0.52f);
            neonBot.transform.localScale = new Vector3(0.92f, 0.18f, 0.08f);
            DestroyImmediate(neonBot.GetComponent<Collider>());
            neonBot.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            // Background support post
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "SignSupportPost";
            post.transform.SetParent(root.transform);
            post.transform.localPosition = new Vector3(0f, 1.6f, 1.1f);
            post.transform.localScale = new Vector3(0.25f, 3.2f, 0.25f);
            DestroyImmediate(post.GetComponent<Collider>());
            post.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var trigger = AttachTrigger(root, ParkourMoveType.SlideSign, beat, 1.0f, 0f, Palette.MagentaHot);
            _spawnedObstacles.Add(trigger);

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
            pole.transform.localPosition = new Vector3(0.25f, 1.45f, 0f);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            pole.transform.localScale = new Vector3(0.34f, 3.1f, 0.9f);
            pole.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var targetPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            targetPad.name = "KickTargetStar";
            targetPad.transform.SetParent(pole.transform);
            targetPad.transform.localPosition = new Vector3(-0.55f, 0.05f, 0f);
            targetPad.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            targetPad.transform.localScale = new Vector3(0.55f, 0.14f, 0.55f);
            DestroyImmediate(targetPad.GetComponent<Collider>());
            targetPad.GetComponent<Renderer>().sharedMaterial = _goldMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "BillboardPanel";
            board.transform.SetParent(root.transform);
            board.transform.localPosition = new Vector3(0.8f, 3.25f, 0.2f);
            board.transform.localScale = new Vector3(2.0f, 1.3f, 0.35f);
            board.GetComponent<Renderer>().sharedMaterial = _goldMat;

            var posterAccent = GameObject.CreatePrimitive(PrimitiveType.Cube);
            posterAccent.name = "PosterStripe";
            posterAccent.transform.SetParent(board.transform);
            posterAccent.transform.localPosition = new Vector3(0f, 0f, -0.52f);
            posterAccent.transform.localScale = new Vector3(0.75f, 0.65f, 0.08f);
            DestroyImmediate(posterAccent.GetComponent<Collider>());
            posterAccent.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            var trigger = AttachTrigger(root, ParkourMoveType.WallKick, beat, 1.6f, 2.6f, Palette.AccentGold);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat + 0.15f, beat + 1.55f, 2.75f, 3);
        }

        ObstacleTrigger AttachTrigger(GameObject root, ParkourMoveType moveType, float targetBeat, float arcBeats, float arcHeight, Color cueColor)
        {
            var trig = root.AddComponent<ObstacleTrigger>();
            trig.moveType = moveType;
            trig.targetBeat = targetBeat;
            trig.arcDurationBeats = arcBeats;
            trig.arcHeight = arcHeight;

            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "BeatCueMarker";
            marker.transform.SetParent(root.transform);
            marker.transform.localPosition = new Vector3(0f, 0.05f, -0.75f);
            marker.transform.localScale = new Vector3(1.1f, 0.1f, 0.85f);
            DestroyImmediate(marker.GetComponent<Collider>());
            var rend = marker.GetComponent<Renderer>();
            rend.sharedMaterial = MakeToonMat("CueMat", Shader.Find("GigDash/ScottPilgrimToon"), cueColor, 1.5f, cueColor * 0.35f);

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
                float y = 4f * peakHeight * t * (1f - t) + 0.55f;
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
            gem.transform.localScale = Vector3.one * 0.44f;
            gem.GetComponent<Renderer>().sharedMaterial = _cyanMat;

            var col = gem.GetComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = Vector3.one * 1.6f;

            gem.AddComponent<BeatDiamond>();
        }

        void BuildDjFinishBooth(Transform parent, float beat)
        {
            float x = beat * unitsPerBeat;
            var booth = new GameObject("DJBoothFinish");
            booth.transform.SetParent(parent);
            booth.transform.position = new Vector3(x, 0f, 0f);

            // Stage desk + twin decks
            var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "TurntableDesk";
            desk.transform.SetParent(booth.transform);
            desk.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            desk.transform.localScale = new Vector3(3.2f, 1.3f, 2.0f);
            desk.GetComponent<Renderer>().sharedMaterial = _signMat;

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

            // Striped DJ Tent Canopy (magenta + cream ribs from banner)
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.name = "TentCanopy";
            canopy.transform.SetParent(booth.transform);
            canopy.transform.localPosition = new Vector3(0.4f, 3.65f, 0.4f);
            canopy.transform.localScale = new Vector3(5.2f, 0.7f, 3.0f);
            DestroyImmediate(canopy.GetComponent<Collider>());
            canopy.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            for (int s = -1; s <= 1; s += 2)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "CanopyStripe";
                stripe.transform.SetParent(canopy.transform);
                stripe.transform.localPosition = new Vector3(s * 0.25f, 0f, -0.51f);
                stripe.transform.localScale = new Vector3(0.22f, 1.02f, 0.05f);
                DestroyImmediate(stripe.GetComponent<Collider>());
                stripe.GetComponent<Renderer>().sharedMaterial = _creamMat;
            }

            // Bouncing Equalizer Columns on the DJ stage
            for (int eq = 0; eq < 5; eq++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"EQBar_{eq}";
                bar.transform.SetParent(booth.transform);
                bar.transform.localPosition = new Vector3(-1.0f + eq * 0.5f, 1.9f + (eq % 2) * 0.25f, 1.1f);
                bar.transform.localScale = new Vector3(0.32f, 1.2f + (eq % 3) * 0.4f, 0.2f);
                DestroyImmediate(bar.GetComponent<Collider>());
                bar.GetComponent<Renderer>().sharedMaterial = (eq % 2 == 0) ? _cyanMat : _goldMat;
                bar.AddComponent<BeatSpeakerPulse>();
            }

            // Pirate Radio Tower & pulsing beacon
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "PirateRadioTower";
            tower.transform.SetParent(booth.transform);
            tower.transform.localPosition = new Vector3(2.8f, 3.3f, 1.5f);
            tower.transform.localScale = new Vector3(0.48f, 6.6f, 0.48f);
            DestroyImmediate(tower.GetComponent<Collider>());
            tower.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "PirateFlag";
            flag.transform.SetParent(tower.transform);
            flag.transform.localPosition = new Vector3(1.5f, 0.35f, 0f);
            flag.transform.localScale = new Vector3(2.6f, 0.22f, 0.18f);
            DestroyImmediate(flag.GetComponent<Collider>());
            flag.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "TowerBeacon";
            beacon.transform.SetParent(tower.transform);
            beacon.transform.localPosition = new Vector3(0f, 0.54f, 0f);
            beacon.transform.localScale = new Vector3(1.5f, 0.14f, 1.5f);
            DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<Renderer>().sharedMaterial = _goldMat;
            beacon.AddComponent<BeatSpeakerPulse>();

            var finishTrig = booth.AddComponent<BoxCollider>();
            finishTrig.isTrigger = true;
            finishTrig.center = new Vector3(0f, 1.5f, 0f);
            finishTrig.size = new Vector3(2.4f, 4.0f, 2.5f);
            booth.AddComponent<DJFinishTrigger>();
        }

        public void UpdateParallax(float cameraX)
        {
            if (_farParallax != null)
                _farParallax.position = new Vector3(cameraX * 0.80f, 0f, 0f);
            if (_midParallax != null)
                _midParallax.position = new Vector3(cameraX * 0.52f, 0f, 0f);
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
