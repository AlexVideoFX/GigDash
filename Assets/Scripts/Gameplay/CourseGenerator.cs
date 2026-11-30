using System.Collections.Generic;
using GigDash.Core;
using UnityEngine;

namespace GigDash.Gameplay
{
    /// <summary>
    /// Builds GigDash's multi-elevation Scott Pilgrim rooftop parkour course:
    /// brick buildings with facade windows, water towers, sagging catenary festoon lights,
    /// detailed amp stacks, neon marquees, billboard trusses, and the DJ festival tent finale.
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
        Material _wireMat;
        Material _hazeMat;

        Transform _farParallax;
        Transform _midParallax;
        readonly List<ObstacleTrigger> _spawnedObstacles = new();
        readonly List<RooftopSpan> _rooftopSpans = new();

        public IReadOnlyList<ObstacleTrigger> SpawnedObstacles => _spawnedObstacles;
        public IReadOnlyList<RooftopSpan> RooftopSpans => _rooftopSpans;
        public float FinishWorldX => finishBeat * unitsPerBeat;

        public (List<ObstacleTrigger> obstacles, List<RooftopSpan> rooftops) BuildCourse()
        {
            ClearExisting();
            EnsureMaterials();

            var root = new GameObject("GeneratedCourse");
            root.transform.SetParent(transform);

            BuildBackdrop(root.transform);

            // Multi-elevation rooftop layout (real vertical parkour!)
            _rooftopSpans.Add(new RooftopSpan { startBeat = -4f, endBeat = 15.2f, topY = 0.0f });
            _rooftopSpans.Add(new RooftopSpan { startBeat = 18.0f, endBeat = 39.2f, topY = 1.2f });
            _rooftopSpans.Add(new RooftopSpan { startBeat = 42.2f, endBeat = 63.2f, topY = 0.3f });
            _rooftopSpans.Add(new RooftopSpan { startBeat = 66.2f, endBeat = 85.2f, topY = 2.0f });
            _rooftopSpans.Add(new RooftopSpan { startBeat = 88.2f, endBeat = 107.2f, topY = 0.8f });
            _rooftopSpans.Add(new RooftopSpan { startBeat = 110.2f, endBeat = finishBeat + 14f, topY = 1.5f });

            for (int i = 0; i < _rooftopSpans.Count; i++)
                CreateBuilding(root.transform, i, _rooftopSpans[i]);

            BuildSpanningCables(root.transform);

            // Intro (y = 0.0)
            SpawnSpeakerVault(root.transform, 8f, 0.0f, 0.0f, perfectArc: false);

            // Gap 1: Climb UP onto Elevated Club Roof (0.0 -> 1.2)
            SpawnLeapGap(root.transform, 15.2f, 2.8f, 0.0f, 1.2f, 2.0f);

            // Verse 1 (y = 1.2)
            SpawnSpeakerVault(root.transform, 21f, 1.2f, 1.2f, perfectArc: true);
            SpawnSignSlide(root.transform, 25f, 1.2f);
            SpawnSpeakerVault(root.transform, 29.5f, 1.2f, 1.2f, perfectArc: false);
            SpawnWallKick(root.transform, 33.5f, 1.2f, 1.2f);

            // Gap 2: Drop DOWN to Alley Roof (1.2 -> 0.3)
            SpawnLeapGap(root.transform, 39.2f, 3.0f, 1.2f, 0.3f, 2.1f);

            // Pre-Chorus 2-Beat Doubles (y = 0.3)
            SpawnSpeakerVault(root.transform, 46f, 0.3f, 0.3f, perfectArc: false);
            SpawnSpeakerVault(root.transform, 48.5f, 0.3f, 0.3f, perfectArc: true);
            SpawnSignSlide(root.transform, 52.5f, 0.3f);
            SpawnWallKick(root.transform, 57f, 0.3f, 0.3f);

            // Gap 3: Launch UP to High Billboard Catwalk (0.3 -> 2.0)
            SpawnLeapGap(root.transform, 63.2f, 3.0f, 0.3f, 2.0f, 2.3f);

            // Chorus High Roof (y = 2.0)
            SpawnSpeakerVault(root.transform, 69.5f, 2.0f, 2.0f, perfectArc: true);
            SpawnSignSlide(root.transform, 74f, 2.0f);
            SpawnWallKick(root.transform, 78f, 2.0f, 2.0f);
            SpawnSpeakerVault(root.transform, 81.5f, 2.0f, 2.0f, perfectArc: false);

            // Gap 4: Big Reverse-Gainer Drop (2.0 -> 0.8)
            SpawnLeapGap(root.transform, 85.2f, 3.0f, 2.0f, 0.8f, 2.2f);

            // Bridge (y = 0.8)
            SpawnSpeakerVault(root.transform, 92f, 0.8f, 0.8f, perfectArc: false);
            SpawnSpeakerVault(root.transform, 95f, 0.8f, 0.8f, perfectArc: true);
            SpawnSignSlide(root.transform, 99.5f, 0.8f);
            SpawnWallKick(root.transform, 103.5f, 0.8f, 0.8f);

            // Gap 5: Final Climb onto Festival Stage Roof (0.8 -> 1.5)
            SpawnLeapGap(root.transform, 107.2f, 3.0f, 0.8f, 1.5f, 2.25f);
            SpawnSpeakerVault(root.transform, 114f, 1.5f, 1.5f, perfectArc: true);

            BuildDjFinishBooth(root.transform, finishBeat, 1.5f);

            return (new List<ObstacleTrigger>(_spawnedObstacles), new List<RooftopSpan>(_rooftopSpans));
        }

        void ClearExisting()
        {
            _spawnedObstacles.Clear();
            _rooftopSpans.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyImmediate(transform.GetChild(i).gameObject);
        }

        void EnsureMaterials()
        {
            var toon = Shader.Find("GigDash/ScottPilgrimToon");
            var brick = Shader.Find("GigDash/RooftopBrick");

            _rooftopMat = new Material(brick) { name = "Course_RooftopBrick" };
            _rooftopMat.SetColor("_BaseColor", Palette.RooftopBrick);
            _rooftopMat.SetColor("_AltBrickColor", Palette.SkyHorizon * 0.88f);
            _rooftopMat.SetColor("_MortarColor", Palette.NightIndigo);
            _rooftopMat.SetVector("_BrickScale", new Vector4(1.4f, 2.6f, 0f, 0f));
            _rooftopMat.SetColor("_OutlineColor", Palette.InkOutline);
            _rooftopMat.SetFloat("_OutlineWidth", 2.0f);

            _speakerMat = MakeToonMat("Course_Speaker", toon, Palette.PropSteel, 2.2f, Color.black);
            _magentaMat = MakeToonMat("Course_Magenta", toon, Palette.MagentaHot, 2.0f, Palette.MagentaHot * 0.48f);
            _cyanMat = MakeToonMat("Course_Cyan", toon, Palette.CyanBeat, 2.0f, Palette.CyanBeat * 0.58f);
            _goldMat = MakeToonMat("Course_Gold", toon, Palette.AccentGold, 2.0f, Palette.AccentGold * 0.45f);
            _skylineMidMat = MakeToonMat("Course_SkylineMid", toon, Palette.SkylineSilhouette, 1.0f, Color.black);
            _skylineFarMat = MakeToonMat("Course_SkylineFar", toon, Palette.NightIndigo * 0.92f, 0f, Color.black);
            _signMat = MakeToonMat("Course_Sign", toon, Palette.NightIndigo, 2.2f, Color.black);
            _creamMat = MakeToonMat("Course_Cream", toon, Palette.CreamText, 2.0f, Palette.CreamText * 0.25f);
            _moonMat = MakeToonMat("Course_Moon", toon, Palette.MagentaHot, 2.0f, Palette.MagentaHot * 0.70f);
            _wireMat = new Material(Shader.Find("Sprites/Default")) { color = Palette.InkOutline };

            _hazeMat = new Material(Shader.Find("Sprites/Default"))
            {
                color = new Color(Palette.MagentaHot.r, Palette.MagentaHot.g, Palette.MagentaHot.b, 0.14f)
            };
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

            // Soft horizon glow ribbon behind the city
            var haze = GameObject.CreatePrimitive(PrimitiveType.Quad);
            haze.name = "HorizonHaze";
            haze.transform.SetParent(_farParallax);
            haze.transform.position = new Vector3(40f, 1.5f, 30f);
            haze.transform.localScale = new Vector3(260f, 6f, 1f);
            DestroyImmediate(haze.GetComponent<Collider>());
            haze.GetComponent<Renderer>().sharedMaterial = _hazeMat;

            // Glowing hot-magenta moon
            var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "MagentaMoon";
            moon.transform.SetParent(_farParallax);
            moon.transform.position = new Vector3(11.5f, 5.2f, 28f);
            moon.transform.localScale = new Vector3(4.0f, 4.0f, 0.2f);
            DestroyImmediate(moon.GetComponent<Collider>());
            moon.GetComponent<Renderer>().sharedMaterial = _moonMat;

            var rng = new System.Random(2026);

            // Far silhouette towers with spires and tiered roofs
            float farX = -18f;
            for (int i = 0; i < 36; i++)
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

                // Tiered penthouse cap
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "PenthouseCap";
                cap.transform.SetParent(bldg.transform);
                cap.transform.localPosition = new Vector3(0f, 0.54f, 0f);
                cap.transform.localScale = new Vector3(0.65f, 0.12f, 1f);
                DestroyImmediate(cap.GetComponent<Collider>());
                cap.GetComponent<Renderer>().sharedMaterial = _skylineFarMat;

                if (i % 2 == 0)
                {
                    var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spire.name = "Antenna";
                    spire.transform.SetParent(bldg.transform);
                    spire.transform.localPosition = new Vector3(0.1f, 0.68f, 0f);
                    spire.transform.localScale = new Vector3(0.05f, 0.22f, 0.2f);
                    DestroyImmediate(spire.GetComponent<Collider>());
                    spire.GetComponent<Renderer>().sharedMaterial = _skylineFarMat;

                    if (i % 4 == 0)
                    {
                        var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        beacon.name = "Beacon";
                        beacon.transform.SetParent(spire.transform);
                        beacon.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                        beacon.transform.localScale = new Vector3(2.2f, 0.6f, 0.8f);
                        DestroyImmediate(beacon.GetComponent<Collider>());
                        beacon.GetComponent<Renderer>().sharedMaterial = _magentaMat;
                    }
                }
                farX += w * 0.88f + 0.7f;
            }

            // Midground detailed buildings with window grids, neon rooftop signs & water towers
            float midX = -14f;
            for (int i = 0; i < 40; i++)
            {
                float w = rng.Next(4, 7);
                float h = rng.Next(4, 7);
                var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bldg.name = $"MidSkyline_{i}";
                bldg.transform.SetParent(_midParallax);
                bldg.transform.position = new Vector3(midX, h * 0.5f - 3.5f, 13f);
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
                        win.transform.localScale = new Vector3(0.07f, 0.05f, 0.05f);
                        DestroyImmediate(win.GetComponent<Collider>());
                        win.GetComponent<Renderer>().sharedMaterial = (i + wy) % 5 == 0 ? _cyanMat : _goldMat;
                    }
                }

                if (i % 5 == 2)
                {
                    var roofNeon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    roofNeon.name = "SkylineNeon";
                    roofNeon.transform.SetParent(bldg.transform);
                    roofNeon.transform.localPosition = new Vector3(0f, 0.56f, -0.1f);
                    roofNeon.transform.localScale = new Vector3(0.55f, 0.10f, 0.2f);
                    DestroyImmediate(roofNeon.GetComponent<Collider>());
                    roofNeon.GetComponent<Renderer>().sharedMaterial = (i % 10 == 2) ? _cyanMat : _magentaMat;
                }

                if (i % 4 == 1)
                {
                    BuildWaterTower(_midParallax, new Vector3(midX + w * 0.15f, h - 3.5f, 12.2f), 0.72f);
                }

                midX += w + 1.2f;
            }
        }

        void CreateBuilding(Transform parent, int index, RooftopSpan span)
        {
            float startX = span.startBeat * unitsPerBeat;
            float endX = span.endBeat * unitsPerBeat;
            float width = Mathf.Max(4f, endX - startX);
            float centerX = (startX + endX) * 0.5f;
            const float buildingHeight = 14f;

            var bldg = new GameObject($"Building_{index}_Y{span.topY:F1}");
            bldg.transform.SetParent(parent);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "BrickFacade";
            body.transform.SetParent(bldg.transform);
            body.transform.position = new Vector3(centerX, span.topY - buildingHeight * 0.5f, 0f);
            body.transform.localScale = new Vector3(width, buildingHeight, 3.6f);
            body.GetComponent<Renderer>().sharedMaterial = _rooftopMat;

            // Dark parapet coping + crenellation teeth along top roof edge
            var coping = GameObject.CreatePrimitive(PrimitiveType.Cube);
            coping.name = "ParapetCoping";
            coping.transform.SetParent(bldg.transform);
            coping.transform.position = new Vector3(centerX, span.topY - 0.10f, -0.05f);
            coping.transform.localScale = new Vector3(width + 0.16f, 0.22f, 3.75f);
            DestroyImmediate(coping.GetComponent<Collider>());
            coping.GetComponent<Renderer>().sharedMaterial = _signMat;

            // Facade recessed windows on front face below rooftop
            for (float wx = startX + 2.2f; wx < endX - 2.0f; wx += 3.6f)
            {
                var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
                frame.name = "FacadeWindowFrame";
                frame.transform.SetParent(bldg.transform);
                frame.transform.position = new Vector3(wx, span.topY - 1.55f, -1.81f);
                frame.transform.localScale = new Vector3(1.1f, 1.35f, 0.08f);
                DestroyImmediate(frame.GetComponent<Collider>());
                frame.GetComponent<Renderer>().sharedMaterial = _signMat;

                var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glass.name = "FacadeWindowGlass";
                glass.transform.SetParent(frame.transform);
                glass.transform.localPosition = new Vector3(0f, 0f, -0.45f);
                glass.transform.localScale = new Vector3(0.76f, 0.78f, 0.3f);
                DestroyImmediate(glass.GetComponent<Collider>());
                bool lit = Mathf.RoundToInt(wx) % 2 == 0;
                glass.GetComponent<Renderer>().sharedMaterial = lit ? _goldMat : _skylineFarMat;
            }

            // Fire-escape landing balcony on right edge of building before gaps
            if (index < _rooftopSpans.Count - 1)
            {
                var balcony = GameObject.CreatePrimitive(PrimitiveType.Cube);
                balcony.name = "EdgeLaunchLip";
                balcony.transform.SetParent(bldg.transform);
                balcony.transform.position = new Vector3(endX - 0.3f, span.topY - 0.15f, -1.4f);
                balcony.transform.localScale = new Vector3(1.1f, 0.25f, 1.2f);
                DestroyImmediate(balcony.GetComponent<Collider>());
                balcony.GetComponent<Renderer>().sharedMaterial = _cyanMat;
            }

            // Detailed rooftop silhouette props pushed cleanly behind play lane (z = 4.2)
            float propBeat = span.startBeat + (index == 0 ? 7.5f : 4.0f);
            int propIdx = 0;
            while (propBeat < span.endBeat - 4f)
            {
                float px = propBeat * unitsPerBeat;
                if (propIdx % 2 == 0)
                    BuildWaterTower(bldg.transform, new Vector3(px, span.topY, 4.2f), 0.85f);
                else
                    BuildVentPipeCluster(bldg.transform, new Vector3(px, span.topY, 3.8f));

                propBeat += 10f;
                propIdx++;
            }
        }

        void BuildWaterTower(Transform parent, Vector3 basePos, float scale)
        {
            var tower = new GameObject("WaterTower");
            tower.transform.SetParent(parent);
            tower.transform.position = basePos;
            tower.transform.localScale = Vector3.one * scale;

            // 4 legs
            for (int lx = -1; lx <= 1; lx += 2)
            {
                for (int lz = -1; lz <= 1; lz += 2)
                {
                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leg.name = "Leg";
                    leg.transform.SetParent(tower.transform);
                    leg.transform.localPosition = new Vector3(lx * 0.42f, 0.65f, lz * 0.42f);
                    leg.transform.localRotation = Quaternion.Euler(lz * -6f, 0f, lx * 6f);
                    leg.transform.localScale = new Vector3(0.11f, 1.35f, 0.11f);
                    DestroyImmediate(leg.GetComponent<Collider>());
                    leg.GetComponent<Renderer>().sharedMaterial = _signMat;
                }
            }

            // Cylindrical barrel (darker silhouette so foreground courier pops cleanly)
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.name = "TankBarrel";
            tank.transform.SetParent(tower.transform);
            tank.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            tank.transform.localScale = new Vector3(1.10f, 0.62f, 1.10f);
            DestroyImmediate(tank.GetComponent<Collider>());
            tank.GetComponent<Renderer>().sharedMaterial = _skylineMidMat;

            // Sleek dome roof cap + finial spire (no jagged stair silhouette)
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "TankDome";
            dome.transform.SetParent(tower.transform);
            dome.transform.localPosition = new Vector3(0f, 2.48f, 0f);
            dome.transform.localScale = new Vector3(1.18f, 0.56f, 1.18f);
            DestroyImmediate(dome.GetComponent<Collider>());
            dome.GetComponent<Renderer>().sharedMaterial = _signMat;

            var finial = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finial.name = "TankFinial";
            finial.transform.SetParent(tower.transform);
            finial.transform.localPosition = new Vector3(0f, 2.86f, 0f);
            finial.transform.localScale = new Vector3(0.08f, 0.30f, 0.08f);
            DestroyImmediate(finial.GetComponent<Collider>());
            finial.GetComponent<Renderer>().sharedMaterial = _signMat;
        }

        void BuildVentPipeCluster(Transform parent, Vector3 basePos)
        {
            var vent = new GameObject("VentCluster");
            vent.transform.SetParent(parent);
            vent.transform.position = basePos;

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "ACBody";
            box.transform.SetParent(vent.transform);
            box.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            box.transform.localScale = new Vector3(1.25f, 0.9f, 0.85f);
            DestroyImmediate(box.GetComponent<Collider>());
            box.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var grille = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            grille.name = "FanGrille";
            grille.transform.SetParent(box.transform);
            grille.transform.localPosition = new Vector3(-0.18f, 0f, -0.52f);
            grille.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            grille.transform.localScale = new Vector3(0.45f, 0.05f, 0.58f);
            DestroyImmediate(grille.GetComponent<Collider>());
            grille.GetComponent<Renderer>().sharedMaterial = _signMat;

            var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = "ExhaustPipe";
            pipe.transform.SetParent(vent.transform);
            pipe.transform.localPosition = new Vector3(0.85f, 0.85f, 0.1f);
            pipe.transform.localScale = new Vector3(0.24f, 0.85f, 0.24f);
            DestroyImmediate(pipe.GetComponent<Collider>());
            pipe.GetComponent<Renderer>().sharedMaterial = _signMat;
        }

        void BuildSpanningCables(Transform parent)
        {
            var cableRoot = new GameObject("FestoonLightCables");
            cableRoot.transform.SetParent(parent);

            var poleAnchors = new List<Vector3>();
            foreach (var span in _rooftopSpans)
            {
                for (float beat = span.startBeat + 2.5f; beat < span.endBeat - 1.5f; beat += 8f)
                {
                    float x = beat * unitsPerBeat;
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pole.name = $"StringLightPole_{beat}";
                    pole.transform.SetParent(cableRoot.transform);
                    pole.transform.position = new Vector3(x, span.topY + 2.15f, 2.1f);
                    pole.transform.localScale = new Vector3(0.14f, 4.3f, 0.14f);
                    DestroyImmediate(pole.GetComponent<Collider>());
                    pole.GetComponent<Renderer>().sharedMaterial = _signMat;

                    poleAnchors.Add(new Vector3(x, span.topY + 4.2f, 2.1f));
                }
            }

            // Connect consecutive poles with real sagging catenary LineRenderers + lush festoon bulbs
            for (int i = 0; i < poleAnchors.Count - 1; i++)
            {
                Vector3 a = poleAnchors[i];
                Vector3 b = poleAnchors[i + 1];
                if (Vector3.Distance(a, b) > 55f) continue;

                var wireGo = new GameObject($"FestoonWire_{i}");
                wireGo.transform.SetParent(cableRoot.transform);
                var lr = wireGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 15;
                lr.startWidth = 0.055f;
                lr.endWidth = 0.055f;
                lr.sharedMaterial = _wireMat;

                for (int p = 0; p < 15; p++)
                {
                    float t = p / 14f;
                    Vector3 pt = Vector3.Lerp(a, b, t);
                    pt.y -= Mathf.Sin(t * Mathf.PI) * 1.15f;
                    lr.SetPosition(p, pt);

                    if (p > 0 && p < 14 && p % 2 == 1)
                    {
                        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        bulb.name = "FestoonBulb";
                        bulb.transform.SetParent(wireGo.transform);
                        bulb.transform.position = pt + Vector3.down * 0.09f;
                        bulb.transform.localScale = Vector3.one * 0.22f;
                        DestroyImmediate(bulb.GetComponent<Collider>());
                        int colMod = (i + p) % 3;
                        bulb.GetComponent<Renderer>().sharedMaterial = colMod == 0 ? _magentaMat : (colMod == 1 ? _goldMat : _cyanMat);
                    }
                }
            }
        }

        void SpawnSpeakerVault(Transform parent, float beat, float startY, float landY, bool perfectArc)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"SpeakerStack_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, startY, 0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "SpeakerCabinet";
            body.transform.SetParent(root.transform);
            body.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            body.transform.localScale = new Vector3(1.22f, 1.36f, 1.15f);
            body.GetComponent<Renderer>().sharedMaterial = _signMat;
            body.AddComponent<BeatSpeakerPulse>();

            // Steel recessed front baffle
            var baffle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baffle.name = "SpeakerBaffle";
            baffle.transform.SetParent(body.transform);
            baffle.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            baffle.transform.localScale = new Vector3(0.86f, 0.88f, 0.96f);
            DestroyImmediate(baffle.GetComponent<Collider>());
            baffle.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            // Top mini amp head with glowing cyan dial bar
            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "AmpHead";
            head.transform.SetParent(body.transform);
            head.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            head.transform.localScale = new Vector3(0.86f, 0.22f, 0.86f);
            DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var dialBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dialBar.name = "AmpDialBar";
            dialBar.transform.SetParent(head.transform);
            dialBar.transform.localPosition = new Vector3(0f, 0f, -0.52f);
            dialBar.transform.localScale = new Vector3(0.75f, 0.35f, 0.1f);
            DestroyImmediate(dialBar.GetComponent<Collider>());
            dialBar.GetComponent<Renderer>().sharedMaterial = _goldMat;

            // Dual layered magenta speaker cones + dark dust caps
            for (int c = 0; c < 2; c++)
            {
                float cy = c == 0 ? 0.21f : -0.21f;
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = $"SpeakerRing_{c}";
                ring.transform.SetParent(body.transform);
                ring.transform.localPosition = new Vector3(0f, cy, -0.52f);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.transform.localScale = new Vector3(0.56f, 0.05f, 0.52f);
                DestroyImmediate(ring.GetComponent<Collider>());
                ring.GetComponent<Renderer>().sharedMaterial = _magentaMat;

                var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cap.name = $"SpeakerCap_{c}";
                cap.transform.SetParent(body.transform);
                cap.transform.localPosition = new Vector3(0f, cy, -0.56f);
                cap.transform.localScale = new Vector3(0.22f, 0.20f, 0.10f);
                DestroyImmediate(cap.GetComponent<Collider>());
                cap.GetComponent<Renderer>().sharedMaterial = _signMat;
            }

            var trigger = AttachTrigger(root, ParkourMoveType.VaultSpeaker, beat, 1.4f, 1.95f, landY, Palette.CyanBeat);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat, beat + 1.4f, startY, landY, 2.0f, perfectArc ? 3 : 2);
        }

        void SpawnLeapGap(Transform parent, float startBeat, float gapBeats, float startY, float landY, float height)
        {
            float x = startBeat * unitsPerBeat;
            var root = new GameObject($"GapEdge_{startBeat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, startY, 0f);

            var trigger = AttachTrigger(root, ParkourMoveType.LeapGap, startBeat, gapBeats, height, landY, Palette.CyanBeat);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, startBeat + 0.2f, startBeat + gapBeats - 0.2f, startY, landY, height + 0.25f, 3);
        }

        void SpawnSignSlide(Transform parent, float beat, float groundY)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"NeonSignSlide_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, groundY, 0f);

            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "OverheadNeonSign";
            sign.transform.SetParent(root.transform);
            sign.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            sign.transform.localScale = new Vector3(2.5f, 1.15f, 0.9f);
            sign.GetComponent<Renderer>().sharedMaterial = _signMat;

            var neonTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            neonTop.name = "NeonTop";
            neonTop.transform.SetParent(sign.transform);
            neonTop.transform.localPosition = new Vector3(0f, 0.34f, -0.52f);
            neonTop.transform.localScale = new Vector3(0.90f, 0.16f, 0.08f);
            DestroyImmediate(neonTop.GetComponent<Collider>());
            neonTop.GetComponent<Renderer>().sharedMaterial = _cyanMat;

            var neonBot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            neonBot.name = "NeonBot";
            neonBot.transform.SetParent(sign.transform);
            neonBot.transform.localPosition = new Vector3(0f, -0.34f, -0.52f);
            neonBot.transform.localScale = new Vector3(0.94f, 0.18f, 0.08f);
            DestroyImmediate(neonBot.GetComponent<Collider>());
            neonBot.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            // Dual gantry support columns behind play lane
            for (int s = -1; s <= 1; s += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = "GantryPost";
                post.transform.SetParent(root.transform);
                post.transform.localPosition = new Vector3(s * 0.95f, 1.45f, 0.95f);
                post.transform.localScale = new Vector3(0.22f, 2.9f, 0.22f);
                DestroyImmediate(post.GetComponent<Collider>());
                post.GetComponent<Renderer>().sharedMaterial = _speakerMat;
            }

            var trigger = AttachTrigger(root, ParkourMoveType.SlideSign, beat, 1.0f, 0f, groundY, Palette.MagentaHot);
            _spawnedObstacles.Add(trigger);

            SpawnDiamond(parent, new Vector3(x, groundY + 0.55f, 0f));
        }

        void SpawnWallKick(Transform parent, float beat, float startY, float landY)
        {
            float x = beat * unitsPerBeat;
            var root = new GameObject($"BillboardWallKick_{beat}");
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(x, startY, 0f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = "AngledTruss";
            pole.transform.SetParent(root.transform);
            pole.transform.localPosition = new Vector3(0.25f, 1.5f, 0f);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, -15f);
            pole.transform.localScale = new Vector3(0.36f, 3.2f, 0.9f);
            pole.GetComponent<Renderer>().sharedMaterial = _speakerMat;

            var targetPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            targetPad.name = "KickTargetStar";
            targetPad.transform.SetParent(pole.transform);
            targetPad.transform.localPosition = new Vector3(-0.55f, 0.05f, 0f);
            targetPad.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            targetPad.transform.localScale = new Vector3(0.60f, 0.16f, 0.60f);
            DestroyImmediate(targetPad.GetComponent<Collider>());
            targetPad.GetComponent<Renderer>().sharedMaterial = _goldMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "BillboardPanel";
            board.transform.SetParent(root.transform);
            board.transform.localPosition = new Vector3(0.85f, 3.35f, 0.2f);
            board.transform.localScale = new Vector3(2.1f, 1.35f, 0.35f);
            board.GetComponent<Renderer>().sharedMaterial = _goldMat;

            var posterAccent = GameObject.CreatePrimitive(PrimitiveType.Cube);
            posterAccent.name = "PosterStripe";
            posterAccent.transform.SetParent(board.transform);
            posterAccent.transform.localPosition = new Vector3(0f, 0f, -0.52f);
            posterAccent.transform.localScale = new Vector3(0.75f, 0.65f, 0.08f);
            DestroyImmediate(posterAccent.GetComponent<Collider>());
            posterAccent.GetComponent<Renderer>().sharedMaterial = _magentaMat;

            var trigger = AttachTrigger(root, ParkourMoveType.WallKick, beat, 1.6f, 2.55f, landY, Palette.AccentGold);
            _spawnedObstacles.Add(trigger);

            SpawnDiamondArc(parent, beat + 0.15f, beat + 1.55f, startY, landY, 2.7f, 3);
        }

        ObstacleTrigger AttachTrigger(GameObject root, ParkourMoveType moveType, float targetBeat, float arcBeats, float arcHeight, float landY, Color cueColor)
        {
            var trig = root.AddComponent<ObstacleTrigger>();
            trig.moveType = moveType;
            trig.targetBeat = targetBeat;
            trig.arcDurationBeats = arcBeats;
            trig.arcHeight = arcHeight;
            trig.landingGroundY = landY;

            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "BeatCueMarker";
            marker.transform.SetParent(root.transform);
            marker.transform.localPosition = new Vector3(0f, 0.06f, -0.75f);
            marker.transform.localScale = new Vector3(1.1f, 0.12f, 0.85f);
            DestroyImmediate(marker.GetComponent<Collider>());
            var rend = marker.GetComponent<Renderer>();
            rend.sharedMaterial = MakeToonMat("CueMat", Shader.Find("GigDash/ScottPilgrimToon"), cueColor, 1.5f, cueColor * 0.4f);

            trig.beatMarkerRenderer = rend;
            trig.beatRingTransform = marker.transform;
            return trig;
        }

        void SpawnDiamondArc(Transform parent, float startBeat, float endBeat, float startY, float endY, float peakHeight, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (i + 1f) / (count + 1f);
                float b = Mathf.Lerp(startBeat, endBeat, t);
                float y = Mathf.Lerp(startY, endY, t) + 4f * peakHeight * t * (1f - t) + 0.55f;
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

        void BuildDjFinishBooth(Transform parent, float beat, float groundY)
        {
            float x = beat * unitsPerBeat;
            var booth = new GameObject("DJBoothFinish");
            booth.transform.SetParent(parent);
            booth.transform.position = new Vector3(x, groundY, 0f);

            // Stage desk + twin decks
            var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = "TurntableDesk";
            desk.transform.SetParent(booth.transform);
            desk.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            desk.transform.localScale = new Vector3(3.4f, 1.3f, 2.0f);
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

            // Striped DJ Tent Canopy + support poles
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.name = "TentCanopy";
            canopy.transform.SetParent(booth.transform);
            canopy.transform.localPosition = new Vector3(0.4f, 3.7f, 0.4f);
            canopy.transform.localScale = new Vector3(5.6f, 0.75f, 3.2f);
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

                var tentPole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tentPole.name = "TentPole";
                tentPole.transform.SetParent(booth.transform);
                tentPole.transform.localPosition = new Vector3(0.4f + s * 2.5f, 1.85f, 1.3f);
                tentPole.transform.localScale = new Vector3(0.18f, 3.7f, 0.18f);
                DestroyImmediate(tentPole.GetComponent<Collider>());
                tentPole.GetComponent<Renderer>().sharedMaterial = _signMat;
            }

            // Bouncing Equalizer Columns + Cheering Crowd Silhouettes
            for (int eq = 0; eq < 7; eq++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"EQBar_{eq}";
                bar.transform.SetParent(booth.transform);
                bar.transform.localPosition = new Vector3(-1.4f + eq * 0.46f, 1.9f + (eq % 2) * 0.25f, 1.2f);
                bar.transform.localScale = new Vector3(0.30f, 1.2f + (eq % 3) * 0.4f, 0.2f);
                DestroyImmediate(bar.GetComponent<Collider>());
                bar.GetComponent<Renderer>().sharedMaterial = (eq % 2 == 0) ? _cyanMat : _goldMat;
                bar.AddComponent<BeatSpeakerPulse>();
            }

            for (int f = 0; f < 6; f++)
            {
                var fan = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fan.name = $"CrowdFan_{f}";
                fan.transform.SetParent(booth.transform);
                fan.transform.localPosition = new Vector3(-2.6f + f * 1.05f, 0.65f, 1.6f);
                fan.transform.localScale = new Vector3(0.45f, 0.65f, 0.45f);
                DestroyImmediate(fan.GetComponent<Collider>());
                fan.GetComponent<Renderer>().sharedMaterial = _skylineFarMat;
                fan.AddComponent<BeatSpeakerPulse>();
            }

            // Pirate Radio Tower & pulsing beacon
            var tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "PirateRadioTower";
            tower.transform.SetParent(booth.transform);
            tower.transform.localPosition = new Vector3(3.1f, 3.3f, 1.6f);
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
            finishTrig.size = new Vector3(2.6f, 4.0f, 2.5f);
            booth.AddComponent<DJFinishTrigger>();
        }

        public void UpdateParallax(float cameraX)
        {
            if (_farParallax != null)
                _farParallax.position = new Vector3(cameraX * 0.78f, 0f, 0f);
            if (_midParallax != null)
                _midParallax.position = new Vector3(cameraX * 0.50f, 0f, 0f);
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
