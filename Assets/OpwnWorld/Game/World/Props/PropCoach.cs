using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>The long-distance coach that waits at the platforms of the bus terminals. It lies along Z, front to +Z.</summary>
    public static partial class PropBuilder
    {
        static readonly Color[] CoachPaints = { Hex("#2F9FB0"), Hex("#C8443A"), Hex("#2F5F9A"), Hex("#3E9A62"), Hex("#E0A52E") };
        static readonly Color[] CoachAccents = { Hex("#E8795B"), Hex("#F2C230"), Hex("#7FB6E6"), Hex("#F4EFE2"), Hex("#3E4A5E") };

        static bool BuildCoach(Transform root, string type, float x, float z)
        {
            if (type != "coach") return false;
            float h = H(x, z, 1);
            CoachModel().Spawn(root, new[] { CWhite, Hex("#2B3A4A"), CRubber, Hex("#C9CED6"), CMetalDark, Hex("#FFF1B8"), Hex("#D9534F"), Pick(CoachPaints, h), Pick(CoachAccents, h) });
            return true;
        }

        static bool CoachBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            if (type != "coach") return false;
            center = new Vector3(0f, 1.65f, 0f); size = new Vector3(3.2f, 3.4f, 10.2f);
            return true;
        }

        /// <summary>Palette: 0 body, 1 tinted glass, 2 rubber, 3 hub, 4 dark trim, 5 headlamp, 6 tail lamp, 7 livery, 8 livery accent.</summary>
        static OutdoorModel CoachModel()
        {
            if (OutdoorModel.TryGet("coach", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, Hex("#2B3A4A"), CRubber, Hex("#C9CED6"), CMetalDark, Hex("#FFF1B8"), Hex("#D9534F"), CoachPaints[0], CoachAccents[0]);
            const float half = 4.9f, side = 1.25f;
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.RBox(V(0f, 1.78f, 0f), V(side * 2f, 2.6f, half * 2f), 0.3f, 3);
            s.RBox(V(0f, 3.13f, -1.0f), V(1.5f, 0.2f, 2.4f), 0.08f);                           // air conditioning on the roof
            s.RBox(V(0f, 3.11f, 2.6f), V(0.9f, 0.12f, 0.9f), 0.05f);                           // roof hatch
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(V(k * 1.2f, 2.55f, half - 0.25f), V(k * 1.52f, 2.3f, half + 0.12f), 0.035f, 5);   // mirror arm
                s.RBox(V(k * 1.53f, 2.1f, half + 0.14f), V(0.14f, 0.42f, 0.08f), 0.03f);
            }
            // Livery: a broad band under the windows and a thin one below it, sweeping up at the back.
            s.Use(OutdoorSurface.PaintedMetal, 7);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Box(V(k * (side + 0.006f), 1.55f, 0.2f), V(0.02f, 0.3f, 8.6f));
                s.Box(V(k * (side + 0.006f), 2.02f, -4.1f), V(0.02f, 1.25f, 0.7f));
            }
            s.Use(OutdoorSurface.PaintedMetal, 8);
            for (int k = -1; k <= 1; k += 2) s.Box(V(k * (side + 0.006f), 1.28f, 0.2f), V(0.02f, 0.1f, 8.6f));
            // Glass: a band of windows on each side, the windscreen and the rear window.
            s.Use(OutdoorSurface.Glass, 1);
            for (int k = -1; k <= 1; k += 2) s.Box(V(k * (side + 0.004f), 2.3f, 0.45f), V(0.02f, 0.8f, 8.3f));
            s.Box(V(0f, 2.0f, half + 0.004f), V(1.86f, 1.1f, 0.02f));
            s.Box(V(0f, 2.3f, -half - 0.004f), V(1.7f, 0.6f, 0.02f));
            s.Use(OutdoorSurface.PaintedMetal, 0);
            for (float z = -3.2f; z <= 4.2f; z += 1.48f)
                for (int k = -1; k <= 1; k += 2) s.Box(V(k * (side + 0.012f), 2.3f, z), V(0.02f, 0.8f, 0.08f));   // window pillars
            s.Use(OutdoorSurface.Plastic, 4);
            s.Box(V(0f, 2.68f, half + 0.006f), V(1.5f, 0.16f, 0.02f));                          // destination board
            s.Box(V(0f, 2.0f, half + 0.012f), V(0.04f, 1.1f, 0.02f));                           // windscreen divider
            s.Rod(V(-0.5f, 1.5f, half + 0.03f), V(-0.05f, 2.1f, half + 0.03f), 0.015f, 4);      // wipers
            s.Rod(V(0.5f, 1.5f, half + 0.03f), V(0.95f, 2.1f, half + 0.03f), 0.015f, 4);
            s.Box(V(side + 0.014f, 1.62f, 3.55f), V(0.02f, 2.1f, 0.04f));                       // the door, on the kerb side
            s.Box(V(side + 0.014f, 1.62f, 4.45f), V(0.02f, 2.1f, 0.04f));
            s.Box(V(side + 0.014f, 2.66f, 4.0f), V(0.02f, 0.04f, 0.94f));
            for (float z = -2.4f; z <= 2.2f; z += 1.5f)
                for (int k = -1; k <= 1; k += 2) s.Box(V(k * (side + 0.014f), 0.92f, z), V(0.02f, 0.46f, 0.03f));  // luggage hatches
            s.RBox(V(0f, 0.62f, half + 0.02f), V(2.4f, 0.3f, 0.14f), 0.06f);                    // bumpers
            s.RBox(V(0f, 0.62f, -half - 0.02f), V(2.4f, 0.3f, 0.14f), 0.06f);
            s.Box(V(0f, 1.0f, -half - 0.006f), V(1.3f, 0.5f, 0.02f));                           // engine grille
            foreach (float z in new[] { 3.0f, -2.6f, -3.75f })
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 c = V(k * 1.06f, 0.5f, z);
                    s.Use(OutdoorSurface.Rubber, 2).Torus(c, OutdoorSculpt.Along(Vector3.right), 0.33f, 0.17f, 16, 6, 1.15f);
                    s.Use(OutdoorSurface.Rubber, 2).Drum(c - Vector3.right * (k * 0.08f), Vector3.right, 0.56f, 0.14f, 14);   // dark arch
                    s.Use(OutdoorSurface.Metal, 3).Drum(c + Vector3.right * (k * 0.12f), Vector3.right, 0.24f, 0.1f, 12);
                    s.Use(OutdoorSurface.Metal, 4).Drum(c + Vector3.right * (k * 0.18f), Vector3.right, 0.08f, 0.04f, 8);
                }
            s.Use(OutdoorSurface.Lamp, 5);
            s.RBox(V(-0.88f, 0.98f, half + 0.01f), V(0.42f, 0.16f, 0.06f), 0.025f);
            s.RBox(V(0.88f, 0.98f, half + 0.01f), V(0.42f, 0.16f, 0.06f), 0.025f);
            s.Use(OutdoorSurface.Plastic, 6);
            s.RBox(V(-0.98f, 1.2f, -half - 0.01f), V(0.2f, 0.46f, 0.06f), 0.025f);
            s.RBox(V(0.98f, 1.2f, -half - 0.01f), V(0.2f, 0.46f, 0.06f), 0.025f);
            return s.Bake("coach");
        }
    }
}
