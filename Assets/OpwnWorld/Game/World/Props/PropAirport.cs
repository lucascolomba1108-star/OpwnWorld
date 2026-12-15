using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The airfield: airliners at their stands, light aircraft, the control tower, boarding bridges, the hangar and the
    /// small things that make an apron (windsock, floodlights, radar, baggage carts, perimeter fence).
    /// Aircraft and vehicles point towards +Z; the hangar and the bridges open towards -Z / +Z as noted on each model.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color[] Liveries = { Hex("#1F5FA8"), Hex("#C8372D"), Hex("#168A7A"), Hex("#E08A1E"), Hex("#5B3E96") };
        static readonly Color CAircraftWhite = Hex("#F4F5F7"), CAircraftGrey = Hex("#C3C8CF"), CCockpit = Hex("#22303D"), CTaxiYellow = Hex("#F2C230");

        static bool BuildAirport(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "airliner":
                    AirlinerModel().Spawn(root, new[] { CAircraftWhite, Pick(Liveries, h), CAircraftGrey, CCockpit, Hex("#8A9099"), CRubber, CTaxiYellow, Hex("#3A3F47") });
                    return true;
                case "light_plane":
                    LightPlaneModel().Spawn(root, new[] { CAircraftWhite, Pick(Liveries, h2), CCockpit, CRubber, CMetal });
                    return true;
                case "control_tower":
                    ControlTowerModel().Spawn(root, new[] { Hex("#E8E6E0"), Hex("#C8372D"), Hex("#8FC4D6"), CMetalDark, CWhite, Hex("#FF5A4A"), Hex("#B9B4A8") });
                    return true;
                case "jet_bridge":
                    JetBridgeModel().Spawn(root, new[] { Hex("#ECEEF0"), Hex("#8FC4D6"), CMetal, CRubber, Hex("#2B3138"), Hex("#1F5FA8") });
                    return true;
                case "hangar":
                {
                    HangarModel().Spawn(root, new[] { Hex("#D5D9DD"), Hex("#6F8FA8"), Hex("#22272E"), Hex("#A9B0B8"), Hex("#9FD0E0"), CTaxiYellow });
                    var t = OutdoorModel.Child(root, "Static");
                    Prims.Text(t, "Name", "HANGAR " + (1 + (int)(h * 3f)), new Vector3(0f, 8.3f, -11.12f), Quaternion.identity, 0.9f, Hex("#2B3138"));
                    return true;
                }
                case "windsock":
                    WindsockModel().Spawn(root, new[] { CMetal, Hex("#F26A2E"), CWhite }, 1f, 0f, h * 5f);
                    return true;
                case "floodlight":
                    FloodlightModel().Spawn(root, new[] { CMetal, Hex("#FFF4CF"), CMetalDark, CStoneDark });
                    return true;
                case "radar":
                    RadarModel().Spawn(root, new[] { CWhite, Hex("#E0533D"), CMetal, CStoneDark });
                    return true;
                case "baggage_train":
                    BaggageTrainModel().Spawn(root, new[] { CTaxiYellow, CRubber, CMetal, Hex("#3E6FB0"), Hex("#B5483A"), Hex("#4C8F55"), CMetalDark });
                    return true;
                case "airfence":
                    AirFenceModel().Spawn(root, new[] { Hex("#8E959E"), Hex("#6B7280") });
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ shapes shared by the aircraft

        /// <summary>Ellipse in the XY plane at depth z (a fuselage frame).</summary>
        static Vector3[] FrameXY(float z, float rx, float ry, float cy, int n, float cx = 0f)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                ring[i] = new Vector3(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry, z);
            }
            return ring;
        }

        /// <summary>Wing section at span position x: an ellipse in the ZY plane, chord long and thick tall.</summary>
        static Vector3[] SectionZY(float x, float y, float zCenter, float chord, float thick, int n = 10)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                ring[i] = new Vector3(x, y + Mathf.Sin(a) * thick * 0.5f, zCenter + Mathf.Cos(a) * chord * 0.5f);
            }
            return ring;
        }

        /// <summary>Fin section at height y: an ellipse in the ZX plane.</summary>
        static Vector3[] SectionZX(float y, float zCenter, float chord, float thick, int n = 10)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                ring[i] = new Vector3(Mathf.Sin(a) * thick * 0.5f, y, zCenter + Mathf.Cos(a) * chord * 0.5f);
            }
            return ring;
        }

        static void Surface(OutdoorSculpt s, Vector3[] root, Vector3[] tip) => s.Loft(new List<Vector3[]> { root, tip }, true, true);

        static void Wheel(OutdoorSculpt s, int rubber, int hub, Vector3 c, float r, float w)
        {
            s.Use(OutdoorSurface.Rubber, rubber).Drum(c, Vector3.right, r, w, 14);
            s.Use(OutdoorSurface.Metal, hub).Drum(c, Vector3.right, r * 0.45f, w + 0.04f, 10);
        }

        // ------------------------------------------------------------------ airliner

        /// <summary>
        /// Twin-engine airliner, 30 m long, nose towards +Z. Palette: 0 fuselage, 1 livery (fin, engines, cheat line),
        /// 2 wings and belly, 3 windows, 4 engine metal, 5 tyres, 6 stand paint, 7 dark metal.
        /// </summary>
        static OutdoorModel AirlinerModel()
        {
            if (OutdoorModel.TryGet("airliner", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CAircraftWhite, Liveries[0], CAircraftGrey, CCockpit, Hex("#8A9099"), CRubber, CTaxiYellow, Hex("#3A3F47"));
            const float cy = 3.6f, r = 1.75f;

            // Stand markings on the apron: lead-in line, stop bar and the safety outline round the engines.
            s.Use(OutdoorSurface.Ground, 6);
            s.Flat(V(0f, 0.045f, 3f), 0.28f, 34f);
            s.Flat(V(0f, 0.045f, 12.2f), 3.2f, 0.28f);
            s.Flat(V(0f, 0.045f, -15.6f), 5f, 0.22f);

            // Fuselage.
            float[] fz = { -15f, -13.6f, -11.2f, -8f, 10f, 12.2f, 13.6f, 14.5f, 15f };
            float[] fr = { 0.2f, 0.72f, 1.28f, r, r, 1.55f, 1.15f, 0.65f, 0.16f };
            float[] fy = { 0.95f, 0.7f, 0.35f, 0f, 0f, -0.08f, -0.2f, -0.33f, -0.4f };
            var frames = new List<Vector3[]>();
            for (int i = 0; i < fz.Length; i++) frames.Add(FrameXY(fz[i], fr[i], fr[i], cy + fy[i], 16));
            s.Use(OutdoorSurface.PaintedMetal, 0).Loft(frames, true, true);

            // Cheat line, cabin windows, doors and the cockpit glazing.
            for (int side = -1; side <= 1; side += 2)
            {
                s.Use(OutdoorSurface.PaintedMetal, 1).Box(V(side * 1.745f, cy - 0.15f, 1f), V(0.03f, 0.2f, 18f));
                s.Use(OutdoorSurface.Glass, 3);
                for (float wz = -7.4f; wz <= 9.2f; wz += 0.72f)
                    s.RBox(V(side * 1.69f, cy + 0.42f, wz), V(0.05f, 0.3f, 0.24f), 0.02f);
                s.Use(OutdoorSurface.PaintedMetal, 2);
                s.Box(V(side * 1.735f, cy + 0.05f, 10.6f), V(0.03f, 1.75f, 0.85f));   // front door
                s.Box(V(side * 1.735f, cy + 0.05f, -8.6f), V(0.03f, 1.75f, 0.85f));   // rear door
            }
            s.Use(OutdoorSurface.Glass, 3);
            s.RBox(V(0f, cy + 0.42f, 13.05f), V(2.1f, 0.5f, 1.0f), 0.2f, Quaternion.Euler(24f, 0f, 0f), 2);
            s.RBox(V(0f, cy + 0.1f, 14.25f), V(0.9f, 0.3f, 0.7f), 0.14f, Quaternion.Euler(40f, 0f, 0f));   // radome seam hint

            // Wings, tailplane and fin.
            for (int side = -1; side <= 1; side += 2)
            {
                s.Use(OutdoorSurface.PaintedMetal, 2);
                Surface(s, SectionZY(side * 1.2f, 2.55f, 0.4f, 6.4f, 0.55f), SectionZY(side * 13.6f, 3.35f, -5.6f, 1.8f, 0.16f));
                Surface(s, SectionZY(side * 0.7f, cy + 0.75f, -12.4f, 3.3f, 0.26f), SectionZY(side * 5.4f, cy + 1.05f, -14.5f, 1.2f, 0.1f));
                // Winglet.
                s.Use(OutdoorSurface.PaintedMetal, 1);
                Surface(s, SectionZY(side * 13.6f, 3.35f, -5.6f, 1.7f, 0.12f), SectionZY(side * 14.0f, 4.9f, -6.3f, 0.7f, 0.06f));
                // Flap track fairings under the wing.
                s.Use(OutdoorSurface.PaintedMetal, 2);
                for (int k = 0; k < 3; k++)
                    s.Capsule(V(side * (4.2f + k * 2.8f), 2.45f + k * 0.16f, -3.6f - k * 1.2f), Quaternion.Euler(90f, 0f, 0f), 0.16f, 1.9f, 6);
            }
            s.Use(OutdoorSurface.PaintedMetal, 1);
            var fin = new List<Vector3[]> { SectionZX(cy + 1.2f, -11.9f, 5.2f, 0.34f), SectionZX(cy + 3.4f, -13.4f, 3.2f, 0.24f), SectionZX(cy + 6.0f, -15.0f, 1.7f, 0.12f) };
            s.Loft(fin, true, true);

            // Engines on pylons, ahead of the wing.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 e = V(side * 5.0f, 1.78f, 3.0f);
                var nacelle = new List<Vector3[]>();
                float[] nz = { -1.9f, -1.2f, 0.4f, 1.5f, 1.75f }, nr = { 0.55f, 0.86f, 1.0f, 0.98f, 0.86f };
                for (int i = 0; i < nz.Length; i++) nacelle.Add(FrameXY(e.z + nz[i], nr[i], nr[i], e.y, 14, e.x));
                s.Use(OutdoorSurface.PaintedMetal, 1).Loft(nacelle, true, false);
                s.Use(OutdoorSurface.Metal, 4).Drum(V(e.x, e.y, e.z + 1.68f), Vector3.forward, 0.86f, 0.1f, 14);     // intake lip
                s.Use(OutdoorSurface.Metal, 7).Drum(V(e.x, e.y, e.z + 1.5f), Vector3.forward, 0.78f, 0.1f, 14);      // fan
                s.Use(OutdoorSurface.Metal, 4).Ball(V(e.x, e.y, e.z + 1.56f), V(0.24f, 0.24f, 0.34f), 1);            // spinner
                s.Use(OutdoorSurface.Metal, 7).Drum(V(e.x, e.y, e.z - 2.1f), Vector3.forward, 0.42f, 0.6f, 10);      // exhaust
                s.Use(OutdoorSurface.PaintedMetal, 2).RBox(V(e.x, 2.55f, 2.2f), V(0.22f, 0.75f, 3.0f), 0.08f);       // pylon
            }

            // Landing gear.
            s.Use(OutdoorSurface.Metal, 4);
            s.Rod(V(0f, 0.5f, 11.4f), V(0f, 2.0f, 11.6f), 0.11f, 8);
            for (int side = -1; side <= 1; side += 2) s.Rod(V(side * 2.7f, 0.6f, -1.4f), V(side * 2.5f, 2.5f, -1.2f), 0.15f, 8);
            for (int side = -1; side <= 1; side += 2)
            {
                Wheel(s, 5, 4, V(side * 0.24f, 0.45f, 11.4f), 0.45f, 0.26f);
                Wheel(s, 5, 4, V(side * 2.7f - 0.3f, 0.6f, -1.4f), 0.6f, 0.34f);
                Wheel(s, 5, 4, V(side * 2.7f + 0.3f, 0.6f, -1.4f), 0.6f, 0.34f);
            }
            // Beacon and antennas.
            s.Use(OutdoorSurface.Lamp, 1).Ball(V(0f, cy + r + 0.08f, 2f), 0.12f, 1);
            s.Use(OutdoorSurface.Metal, 7).Box(V(0f, cy + r + 0.2f, 6f), V(0.04f, 0.4f, 0.5f));
            return s.Bake("airliner");
        }

        // ------------------------------------------------------------------ light aircraft

        /// <summary>High-wing single-engine aeroplane, nose towards +Z. Palette: 0 body, 1 stripe, 2 glass, 3 tyres, 4 metal.</summary>
        static OutdoorModel LightPlaneModel()
        {
            if (OutdoorModel.TryGet("light_plane", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CAircraftWhite, Liveries[1], CCockpit, CRubber, CMetal);
            const float cy = 1.35f;
            float[] fz = { -4.1f, -2.6f, -0.8f, 1.2f, 2.6f, 3.3f }, fr = { 0.1f, 0.3f, 0.6f, 0.64f, 0.52f, 0.36f }, fy = { 0.4f, 0.22f, 0.05f, 0f, -0.05f, -0.05f };
            var frames = new List<Vector3[]>();
            for (int i = 0; i < fz.Length; i++) frames.Add(FrameXY(fz[i], fr[i] * 0.88f, fr[i], cy + fy[i], 12));
            s.Use(OutdoorSurface.PaintedMetal, 0).Loft(frames, true, true);
            s.Use(OutdoorSurface.Glass, 2).RBox(V(0f, cy + 0.42f, 0.9f), V(1.02f, 0.56f, 1.7f), 0.16f, 2);
            s.Use(OutdoorSurface.PaintedMetal, 0);
            Surface(s, SectionZY(-5.3f, 2.2f, 0.7f, 1.3f, 0.14f), SectionZY(5.3f, 2.2f, 0.7f, 1.3f, 0.14f));        // wing
            Surface(s, SectionZY(-1.7f, cy + 0.3f, -3.6f, 0.9f, 0.07f), SectionZY(1.7f, cy + 0.3f, -3.6f, 0.9f, 0.07f));   // tailplane
            s.Use(OutdoorSurface.PaintedMetal, 1);
            Surface(s, SectionZX(cy + 0.3f, -3.4f, 1.5f, 0.1f), SectionZX(cy + 1.7f, -4.0f, 0.7f, 0.06f));           // fin
            for (int side = -1; side <= 1; side += 2)
            {
                s.Use(OutdoorSurface.PaintedMetal, 1).Box(V(side * 0.565f, cy - 0.05f, 0.2f), V(0.02f, 0.14f, 4.2f));
                s.Use(OutdoorSurface.Metal, 4).Rod(V(side * 0.5f, 1.0f, 0.7f), V(side * 2.5f, 2.14f, 0.7f), 0.04f, 6);   // wing strut
                s.Rod(V(side * 0.45f, 0.95f, 0.1f), V(side * 1.15f, 0.26f, 0.1f), 0.045f, 6);                        // gear leg
                Wheel(s, 3, 4, V(side * 1.15f, 0.24f, 0.1f), 0.24f, 0.14f);
            }
            s.Use(OutdoorSurface.Metal, 4).Rod(V(0f, 0.85f, 2.5f), V(0f, 0.24f, 2.7f), 0.04f, 6);
            Wheel(s, 3, 4, V(0f, 0.22f, 2.7f), 0.2f, 0.12f);
            // Spinner and propeller.
            s.Use(OutdoorSurface.Metal, 4).Ball(V(0f, cy - 0.05f, 3.42f), V(0.16f, 0.16f, 0.28f), 1);
            s.Use(OutdoorSurface.Metal, 4).RBox(V(0f, cy - 0.05f, 3.46f), V(0.14f, 1.9f, 0.04f), 0.02f, Quaternion.Euler(0f, 0f, 28f));
            return s.Bake("light_plane");
        }

        // ------------------------------------------------------------------ control tower

        /// <summary>Control tower, 27 m tall. Palette: 0 concrete, 1 warning red, 2 glass, 3 dark metal, 4 white, 5 beacon, 6 base stone.</summary>
        static OutdoorModel ControlTowerModel()
        {
            if (OutdoorModel.TryGet("control_tower", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#E8E6E0"), Hex("#C8372D"), Hex("#8FC4D6"), CMetalDark, CWhite, Hex("#FF5A4A"), Hex("#B9B4A8"));
            // Equipment building at the foot.
            s.Use(OutdoorSurface.Stone, 6).RBox(V(0f, 0.15f, 0f), V(8.4f, 0.3f, 8.4f), 0.05f);
            s.Use(OutdoorSurface.Stone, 0).RBox(V(0f, 2.1f, 0f), V(7.6f, 3.6f, 7.6f), 0.08f);
            s.Use(OutdoorSurface.Stone, 4).RBox(V(0f, 3.98f, 0f), V(7.9f, 0.22f, 7.9f), 0.05f);
            s.Use(OutdoorSurface.Glass, 2);
            for (int k = 0; k < 4; k++)
            {
                s.Push(Vector3.zero, k * 90f);
                s.Box(V(0f, 2.4f, -3.81f), V(5.4f, 1.1f, 0.04f));
                s.Pop();
            }
            s.Use(OutdoorSurface.PaintedMetal, 3).Box(V(1.6f, 1.1f, -3.83f), V(1.1f, 2.2f, 0.06f));   // door
            // Shaft: eight-sided, tapering, with two warning bands.
            s.Use(OutdoorSurface.Stone, 0).Cone(V(0f, 4f, 0f), 2.3f, 1.85f, 16.2f, 8);
            s.Use(OutdoorSurface.PaintedMetal, 1).Cone(V(0f, 16.4f, 0f), 2.0f, 1.94f, 1.3f, 8);
            s.Use(OutdoorSurface.PaintedMetal, 1).Cone(V(0f, 9.4f, 0f), 2.2f, 2.15f, 1.0f, 8);
            s.Use(OutdoorSurface.Glass, 2);
            for (int k = 0; k < 5; k++) s.Box(V(0f, 6.2f + k * 2.3f, -2.19f + k * 0.064f), V(0.7f, 1.1f, 0.04f));   // stair windows
            // Flare, gallery and the glass cab leaning outwards.
            s.Use(OutdoorSurface.Stone, 0).Cone(V(0f, 20.2f, 0f), 1.85f, 3.9f, 1.5f, 8);
            s.Use(OutdoorSurface.Stone, 4).Cyl(V(0f, 21.7f, 0f), 4.3f, 0.28f, 16);
            s.Use(OutdoorSurface.Metal, 3).Torus(V(0f, 22.85f, 0f), Quaternion.identity, 4.15f, 0.05f, 24, 5);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                s.Rod(V(Mathf.Cos(a) * 4.15f, 21.95f, Mathf.Sin(a) * 4.15f), V(Mathf.Cos(a) * 4.15f, 22.85f, Mathf.Sin(a) * 4.15f), 0.035f, 4);
            }
            s.Use(OutdoorSurface.Glass, 2).Cone(V(0f, 21.98f, 0f), 2.9f, 3.6f, 2.7f, 8);
            s.Use(OutdoorSurface.Metal, 3);
            for (int k = 0; k < 8; k++)
            {
                float a = (k + 0.5f) * Mathf.PI / 4f + Mathf.PI / 8f;
                s.Rod(V(Mathf.Cos(a) * 2.92f, 21.98f, Mathf.Sin(a) * 2.92f), V(Mathf.Cos(a) * 3.62f, 24.68f, Mathf.Sin(a) * 3.62f), 0.07f, 4);
            }
            s.Use(OutdoorSurface.PaintedMetal, 4).Cone(V(0f, 24.68f, 0f), 4.0f, 3.5f, 0.45f, 8);
            s.Use(OutdoorSurface.PaintedMetal, 4).Cone(V(0f, 25.13f, 0f), 3.5f, 1.2f, 0.5f, 8);
            // Roof gear: antennas, a small dome and the red beacon.
            s.Use(OutdoorSurface.Metal, 3);
            s.Rod(V(1.2f, 25.4f, 0.4f), V(1.2f, 28.4f, 0.4f), 0.04f, 5);
            s.Rod(V(-1.3f, 25.4f, -0.6f), V(-1.3f, 27.6f, -0.6f), 0.035f, 5);
            s.Rod(V(0.2f, 25.5f, -1.4f), V(0.2f, 27.0f, -1.4f), 0.03f, 5);
            s.Use(OutdoorSurface.PaintedMetal, 4).Ball(V(-0.3f, 25.95f, 0.5f), 0.75f, 2);
            s.Use(OutdoorSurface.Lamp, 5).Ball(V(1.2f, 28.5f, 0.4f), 0.16f, 1);
            return s.Bake("control_tower");
        }

        // ------------------------------------------------------------------ boarding bridge

        /// <summary>
        /// Boarding bridge: rotunda at the origin (against the terminal), tunnel running 14 m towards +Z, cab at the end
        /// docking to an aircraft on its -X side. Palette: 0 panels, 1 glass, 2 metal, 3 tyres, 4 bellows, 5 stripe.
        /// </summary>
        static OutdoorModel JetBridgeModel()
        {
            if (OutdoorModel.TryGet("jet_bridge", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#ECEEF0"), Hex("#8FC4D6"), CMetal, CRubber, Hex("#2B3138"), Liveries[0]);
            const float y = 4.0f;
            s.Use(OutdoorSurface.Metal, 2).Cyl(V(0f, 0f, 0f), 0.55f, 2.7f, 10);
            s.Use(OutdoorSurface.Stone, 2).Cyl(V(0f, 0f, 0f), 1.0f, 0.25f, 12);
            s.Use(OutdoorSurface.PaintedMetal, 0).Cyl(V(0f, 2.7f, 0f), 1.9f, 2.7f, 14);
            s.Use(OutdoorSurface.PaintedMetal, 0).Cone(V(0f, 5.4f, 0f), 1.98f, 1.5f, 0.3f, 14);
            s.Use(OutdoorSurface.Glass, 1).Cyl(V(0f, 3.7f, 0f), 1.93f, 0.9f, 14);
            // Link back to the terminal wall and the tunnel out to the aircraft.
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, y, -1.9f), V(2.4f, 2.5f, 1.6f), 0.06f);
            s.RBox(V(0f, y, 7.6f), V(2.5f, 2.6f, 11.6f), 0.08f);
            s.RBox(V(0f, y, 13.7f), V(3.1f, 2.8f, 2.0f), 0.1f);
            s.Use(OutdoorSurface.PaintedMetal, 5).Box(V(0f, y - 1.0f, 7.6f), V(2.54f, 0.3f, 11.4f));
            s.Use(OutdoorSurface.Glass, 1);
            for (int side = -1; side <= 1; side += 2) s.Box(V(side * 1.26f, y + 0.35f, 7.6f), V(0.03f, 0.85f, 10.6f));
            s.Box(V(1.56f, y + 0.3f, 13.7f), V(0.03f, 1.1f, 1.4f));
            // Ribs along the tunnel.
            s.Use(OutdoorSurface.Metal, 2);
            for (int k = 0; k < 6; k++) s.Box(V(0f, y, 2.4f + k * 2.1f), V(2.58f, 2.68f, 0.1f));
            // Bellows against the fuselage and the canopy over it.
            s.Use(OutdoorSurface.Rubber, 4).RBox(V(-1.85f, y - 0.05f, 13.7f), V(0.7f, 2.5f, 1.7f), 0.12f, 2);
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(-2.0f, y + 1.35f, 13.7f), V(1.1f, 0.14f, 2.0f), 0.04f);
            // Wheeled support under the outer end.
            s.Use(OutdoorSurface.Metal, 2);
            for (int side = -1; side <= 1; side += 2) s.Box(V(side * 1.0f, 1.45f, 11.4f), V(0.24f, 2.6f, 0.24f));
            s.Box(V(0f, 0.55f, 11.4f), V(2.9f, 0.22f, 0.3f));
            s.Rod(V(-1.0f, 2.6f, 11.4f), V(1.0f, 0.7f, 11.4f), 0.05f, 5);
            for (int side = -1; side <= 1; side += 2) Wheel(s, 3, 2, V(side * 1.35f, 0.42f, 11.4f), 0.42f, 0.3f);
            // Service stair down from the cab.
            s.Use(OutdoorSurface.Metal, 2);
            for (int k = 0; k < 8; k++) s.Box(V(1.9f, 2.6f - k * 0.33f, 12.6f - k * 0.36f), V(0.7f, 0.05f, 0.3f));
            s.Rod(V(2.25f, 3.6f, 12.7f), V(2.25f, 1.0f, 9.9f), 0.03f, 4);
            return s.Bake("jet_bridge");
        }

        // ------------------------------------------------------------------ hangar

        static Vector3[] ArchFrame(float z, float halfWidth, float eave, float ridge, int arc)
        {
            var ring = new Vector3[arc + 3];
            ring[0] = new Vector3(-halfWidth, 0f, z);
            for (int i = 0; i <= arc; i++)
            {
                float a = Mathf.PI - i * Mathf.PI / arc;
                ring[1 + i] = new Vector3(Mathf.Cos(a) * halfWidth, eave + Mathf.Sin(a) * (ridge - eave), z);
            }
            ring[arc + 2] = new Vector3(halfWidth, 0f, z);
            return ring;
        }

        /// <summary>
        /// Arched aircraft hangar, 28 m wide and 22 m deep, doors towards -Z (half open).
        /// Palette: 0 sheeting, 1 doors, 2 dark inside, 3 ribs, 4 roof light, 5 safety yellow.
        /// </summary>
        static OutdoorModel HangarModel()
        {
            if (OutdoorModel.TryGet("hangar", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#D5D9DD"), Hex("#6F8FA8"), Hex("#22272E"), Hex("#A9B0B8"), Hex("#9FD0E0"), CTaxiYellow);
            s.Use(OutdoorSurface.PaintedMetal, 0).Loft(new List<Vector3[]> { ArchFrame(-11f, 14f, 3.2f, 10.4f, 14), ArchFrame(11f, 14f, 3.2f, 10.4f, 14) }, true, true);
            s.Use(OutdoorSurface.Metal, 3);
            for (int k = 0; k < 6; k++)
            {
                float z = -10.6f + k * 4.24f;
                s.Loft(new List<Vector3[]> { ArchFrame(z - 0.16f, 14.14f, 3.2f, 10.54f, 14), ArchFrame(z + 0.16f, 14.14f, 3.2f, 10.54f, 14) }, true, true);
            }
            s.Use(OutdoorSurface.Glass, 4).Box(V(0f, 10.43f, 0f), V(2.4f, 0.1f, 20f));
            // Door wall: a dark opening on one half, the sliding leaves stacked on the other.
            s.Use(OutdoorSurface.PaintedMetal, 2).Box(V(-4.6f, 3.5f, -11.03f), V(11.6f, 7.0f, 0.06f));
            s.Use(OutdoorSurface.PaintedMetal, 1);
            for (int k = 0; k < 3; k++) s.RBox(V(3.5f + k * 3.6f, 3.5f, -11.1f - k * 0.1f), V(3.9f, 7.0f, 0.12f), 0.03f);
            s.RBox(V(-11.6f, 3.5f, -11.1f), V(2.4f, 7.0f, 0.12f), 0.03f);
            s.Use(OutdoorSurface.Metal, 3);
            s.Box(V(0f, 7.12f, -11.14f), V(25.6f, 0.24f, 0.2f));            // door track
            s.Box(V(0f, 0.06f, -11.3f), V(25.6f, 0.12f, 0.5f));
            for (int k = 0; k < 3; k++)
                for (int j = 0; j < 3; j++) s.Box(V(3.5f + k * 3.6f, 1.4f + j * 2.1f, -11.18f - k * 0.1f), V(3.7f, 0.08f, 0.04f));
            s.Use(OutdoorSurface.Glass, 4);
            for (int k = 0; k < 3; k++) s.Box(V(3.5f + k * 3.6f, 5.6f, -11.18f - k * 0.1f), V(2.6f, 0.9f, 0.03f));
            // Painted hold line across the threshold.
            s.Use(OutdoorSurface.Ground, 5).Flat(V(0f, 0.045f, -12.6f), 24f, 0.3f);
            // Lean-to office on the side with a door and windows.
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(15.6f, 1.6f, -4f), V(3.2f, 3.2f, 9f), 0.05f);
            s.Use(OutdoorSurface.Metal, 3).RBox(V(15.6f, 3.26f, -4f), V(3.5f, 0.14f, 9.3f), 0.04f);
            s.Use(OutdoorSurface.Glass, 4);
            s.Box(V(15.2f, 1.9f, -8.53f), V(1.6f, 0.9f, 0.04f));
            s.Use(OutdoorSurface.PaintedMetal, 1).Box(V(16.6f, 1.05f, -8.53f), V(0.8f, 2.1f, 0.04f));
            return s.Bake("hangar");
        }

        // ------------------------------------------------------------------ small things on the field

        /// <summary>Windsock on a mast. Palette: 0 mast, 1 orange, 2 white.</summary>
        static OutdoorModel WindsockModel()
        {
            if (OutdoorModel.TryGet("windsock", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CMetal, Hex("#F26A2E"), CWhite);
            s.Use(OutdoorSurface.Stone, 0).Cyl(V(0f, 0f, 0f), 0.35f, 0.2f, 10);
            s.Use(OutdoorSurface.Metal, 0).Rod(V(0f, 0.2f, 0f), V(0f, 6.2f, 0f), 0.07f, 0.045f, 8);
            s.Use(OutdoorSurface.Metal, 0).Torus(V(0.02f, 6.0f, 0f), OutdoorSculpt.Along(Vector3.right), 0.34f, 0.025f, 14, 4);
            int g = s.Group(V(0f, 6.0f, 0f), OutdoorMotion.Flutter, 2.5f);
            float[] r = { 0.34f, 0.29f, 0.24f, 0.19f, 0.14f };
            for (int k = 0; k < 4; k++)
                OutdoorMeshes.Cylinder(s.Use(OutdoorSurface.Fabric, 1 + k % 2, g).Xf(V(0.04f + k * 0.5f, 6.0f - k * 0.05f, 0f), Quaternion.Euler(0f, 0f, -96f)), r[k], r[k + 1], 0.5f, 10, false);
            return s.Bake("windsock");
        }

        /// <summary>Apron floodlight mast, 14 m. Palette: 0 mast, 1 lamps, 2 lamp housings, 3 footing.</summary>
        static OutdoorModel FloodlightModel()
        {
            if (OutdoorModel.TryGet("floodlight", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CMetal, Hex("#FFF4CF"), CMetalDark, CStoneDark);
            s.Use(OutdoorSurface.Stone, 3).RBox(V(0f, 0.2f, 0f), V(0.9f, 0.4f, 0.9f), 0.04f);
            s.Use(OutdoorSurface.Metal, 0).Rod(V(0f, 0.4f, 0f), V(0f, 14f, 0f), 0.2f, 0.11f, 10);
            s.Use(OutdoorSurface.Metal, 0).Box(V(0f, 13.6f, 0f), V(3.2f, 0.12f, 0.12f));
            s.Use(OutdoorSurface.Metal, 0).Box(V(0f, 12.8f, 0f), V(3.2f, 0.12f, 0.12f));
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 4; k++)
                {
                    Vector3 c = V(-1.2f + k * 0.8f, 13.6f - row * 0.8f, -0.22f);
                    s.Use(OutdoorSurface.PaintedMetal, 2).RBox(c, V(0.62f, 0.5f, 0.3f), 0.05f, Quaternion.Euler(-28f, 0f, 0f));
                    s.Use(OutdoorSurface.Lamp, 1).Box(c + V(0f, -0.08f, -0.15f), V(0.5f, 0.36f, 0.03f), Quaternion.Euler(-28f, 0f, 0f));
                }
            return s.Bake("floodlight");
        }

        /// <summary>Surveillance radar on a lattice tower. Palette: 0 white, 1 red, 2 steel, 3 footing.</summary>
        static OutdoorModel RadarModel()
        {
            if (OutdoorModel.TryGet("radar", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, Hex("#E0533D"), CMetal, CStoneDark);
            s.Use(OutdoorSurface.Stone, 3).RBox(V(0f, 0.15f, 0f), V(4.2f, 0.3f, 4.2f), 0.05f);
            s.Use(OutdoorSurface.Metal, 2);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    s.Rod(V(sx * 1.7f, 0.3f, sz * 1.7f), V(sx * 0.9f, 8.2f, sz * 0.9f), 0.08f, 6);
                    for (int k = 0; k < 3; k++)
                    {
                        float y0 = 0.6f + k * 2.6f, y1 = y0 + 2.4f, w0 = 1.7f - 0.8f * (y0 / 8.2f), w1 = 1.7f - 0.8f * (y1 / 8.2f);
                        s.Rod(V(sx * w0, y0, sz * w0), V(-sx * w1, y1, sz * w1), 0.04f, 4);
                        s.Rod(V(sx * w0, y0, sz * w0), V(sx * w1, y1, -sz * w1), 0.04f, 4);
                    }
                }
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 8.35f, 0f), V(2.4f, 0.3f, 2.4f), 0.05f);
            s.Use(OutdoorSurface.PaintedMetal, 1).Cyl(V(0f, 8.5f, 0f), 0.5f, 0.9f, 10);
            // Antenna: a shallow curved grid, turned a little off axis.
            s.Push(V(0f, 10.2f, 0f), 28f);
            s.Use(OutdoorSurface.PaintedMetal, 1);
            for (int k = -3; k <= 3; k++)
                s.RBox(V(k * 0.72f, 0f, -0.05f * k * k), V(0.7f, 1.6f, 0.1f), 0.03f, Quaternion.Euler(0f, -k * 7f, 0f));
            s.Use(OutdoorSurface.PaintedMetal, 0).Box(V(0f, 0.86f, -0.2f), V(5.0f, 0.1f, 0.14f));
            s.Use(OutdoorSurface.Metal, 2).Rod(V(0f, -0.7f, 0f), V(0f, -0.2f, 1.3f), 0.05f, 5);
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, -0.15f, 1.4f), V(0.3f, 0.3f, 0.3f), 0.05f);
            s.Pop();
            return s.Bake("radar");
        }

        /// <summary>Baggage tug pulling two carts, towards +Z. Palette: 0 tug, 1 tyres, 2 steel, 3..5 bags, 6 dark.</summary>
        static OutdoorModel BaggageTrainModel()
        {
            if (OutdoorModel.TryGet("baggage_train", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CTaxiYellow, CRubber, CMetal, Hex("#3E6FB0"), Hex("#B5483A"), Hex("#4C8F55"), CMetalDark);
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 0.62f, 3.4f), V(1.3f, 0.6f, 2.1f), 0.1f, 2);
            s.RBox(V(0f, 1.0f, 4.0f), V(1.2f, 0.3f, 0.8f), 0.08f);
            s.Use(OutdoorSurface.Plastic, 6).RBox(V(0f, 1.0f, 3.0f), V(0.9f, 0.5f, 0.5f), 0.08f);   // seat
            s.Use(OutdoorSurface.Metal, 2).Rod(V(0f, 1.1f, 3.55f), V(0f, 1.4f, 3.35f), 0.03f, 5);
            s.Torus(V(0f, 1.42f, 3.33f), Quaternion.Euler(-35f, 0f, 0f), 0.17f, 0.02f, 10, 4);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = 0; sz < 2; sz++) Wheel(s, 1, 2, V(sx * 0.62f, 0.3f, 2.75f + sz * 1.3f), 0.3f, 0.2f);
            var rng = new Rng(4217);
            for (int cart = 0; cart < 2; cart++)
            {
                float z0 = 0.4f - cart * 2.9f;
                s.Use(OutdoorSurface.Metal, 2).RBox(V(0f, 0.55f, z0), V(1.4f, 0.1f, 2.5f), 0.03f);
                s.Rod(V(0f, 0.5f, z0 + 1.25f), V(0f, 0.5f, z0 + 1.7f), 0.03f, 4);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Wheel(s, 1, 2, V(sx * 0.62f, 0.24f, z0 + sz * 0.9f), 0.24f, 0.14f);
                        s.Use(OutdoorSurface.Metal, 2).Rod(V(sx * 0.66f, 0.6f, z0 + sz * 1.2f), V(sx * 0.66f, 1.7f, z0 + sz * 1.2f), 0.025f, 4);
                    }
                }
                s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 1.72f, z0), V(1.5f, 0.06f, 2.6f), 0.02f);
                for (int k = 0; k < 7; k++)
                {
                    Vector3 size = V(rng.Range(0.38f, 0.6f), rng.Range(0.24f, 0.4f), rng.Range(0.5f, 0.8f));
                    Vector3 at = V(rng.Range(-0.4f, 0.4f), 0.6f + size.y * 0.5f + (k > 3 ? 0.38f : 0f), z0 + rng.Range(-0.85f, 0.85f));
                    s.Use(OutdoorSurface.Plastic, 3 + k % 3).RBox(at, size, 0.05f, Quaternion.Euler(0f, rng.Range(-12f, 12f), 0f));
                }
            }
            return s.Bake("baggage_train");
        }

        /// <summary>Four metres of perimeter fence along X: posts, rails, wires and an angled top. Palette: 0 wire, 1 posts.</summary>
        static OutdoorModel AirFenceModel()
        {
            if (OutdoorModel.TryGet("airfence", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#8E959E"), Hex("#6B7280"));
            s.Use(OutdoorSurface.Metal, 1);
            for (int k = 0; k < 2; k++)
            {
                float x = -2f + k * 2f;
                s.Rod(V(x, 0f, 0f), V(x, 2.3f, 0f), 0.045f, 5);
                s.Rod(V(x, 2.3f, 0f), V(x, 2.65f, 0.3f), 0.03f, 4);
            }
            s.Rod(V(-2f, 2.28f, 0f), V(2f, 2.28f, 0f), 0.03f, 4);
            s.Rod(V(-2f, 0.12f, 0f), V(2f, 0.12f, 0f), 0.025f, 4);
            s.Use(OutdoorSurface.Metal, 0);
            // Mesh: crossed diagonals, sparse enough to read as chain link from the game camera.
            for (int k = 0; k < 8; k++)
            {
                float x0 = -2f + k * 0.5f;
                s.Rod(V(x0, 0.12f, 0f), V(Mathf.Min(2f, x0 + 2.16f), 0.12f + Mathf.Min(2f, x0 + 2.16f) - x0, 0f), 0.012f, 3, false);
                s.Rod(V(x0 + 0.5f, 0.12f, 0f), V(Mathf.Max(-2f, x0 - 1.66f), 0.12f + (x0 + 0.5f) - Mathf.Max(-2f, x0 - 1.66f), 0f), 0.012f, 3, false);
            }
            for (int k = 0; k < 3; k++) s.Rod(V(-2f, 2.42f + k * 0.1f, 0.1f + k * 0.09f), V(2f, 2.42f + k * 0.1f, 0.1f + k * 0.09f), 0.012f, 3, false);
            return s.Bake("airfence");
        }
    }
}
