using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Arranging the furniture of the home by hand, with one finger: tap a piece to pick it up, tap the floor to choose
    /// where it goes (the floor under it turns green or red), then turn, confirm or put it away from the bar at the
    /// bottom. The rules are the simulation's (<see cref="FurnitureSystem"/>); this class only shows them.
    /// While the mode is on the clock waits and taps do not make the character walk.
    /// </summary>
    public class DecorController
    {
        readonly GameController game;
        string pending;
        bool hasPending;
        GameObject ghost, pad;
        Renderer padRenderer;
        string ghostKey = "";
        bool ghostTurned;
        Material goodMat, badMat;

        public DecorController(GameController game) { this.game = game; }

        public bool Active { get; private set; }
        /// <summary>Piece in hand ("" = none: tap one to pick it up).</summary>
        public string Key { get; private set; } = "";
        /// <summary>Corner of the footprint, in cells relative to the building.</summary>
        public int CellX { get; private set; }
        public int CellZ { get; private set; }
        public bool Turned { get; private set; }
        public bool Valid { get; private set; }
        public string Reason { get; private set; } = "";

        Simulation Sim => game.Sim;
        FurnitureSystem Furniture => Sim.furniture;

        public HomeItem Held => Key == "" ? null : Furniture.Item(Key);
        /// <summary>The piece in hand is not on the floor yet (bought or put away).</summary>
        public bool HeldIsNew { get { var it = Held; return it != null && it.x < 0; } }

        /// <summary>Asked by the simulation (phone app, a piece's panel). Starts on the next frame the game is free.</summary>
        public void Request(string key)
        {
            pending = key ?? "";
            hasPending = true;
        }

        public void Tick()
        {
            if (Sim == null) return;
            if (hasPending && !game.Busy)
            {
                hasPending = false;
                if (Active) Select(pending); else Begin(pending);
            }
            if (!Active) return;
            var home = Furniture.Home;
            if (home == null || game.Player == null || game.Player.CurrentPlaceId != home.placeId || Sim.state.meta.gameOver) { End(); return; }
            if (pad != null)
            {
                // A slow pulse so the spot is easy to find on a small screen.
                float s = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f);
                pad.transform.localScale = new Vector3(s, 1f, s);
            }
        }

        void Begin(string key)
        {
            var home = Furniture.Home;
            if (home == null || game.Player == null || game.Player.CurrentPlaceId != home.placeId)
            {
                game.UI.Toast("Vá para casa para arrumar os móveis.");
                return;
            }
            game.UI.CloseForWorld();
            game.Player.Stop();
            game.Npcs.Engage(null);
            Active = true;
            game.UI.ShowDecor();
            Select(key);
        }

        /// <summary>Picks a piece up ("" lets go of the one in hand).</summary>
        public void Select(string key)
        {
            Key = key ?? "";
            var item = Held;
            if (item == null)
            {
                Key = "";
                ClearGhost();
                game.UI.RefreshDecor();
                return;
            }
            Turned = item.turned;
            if (item.x >= 0) { CellX = item.x; CellZ = item.z; }
            else if (Furniture.FindSpot(Key, out int x, out int z, out bool turned)) { CellX = x; CellZ = z; Turned = turned; }
            else
            {
                var b = Furniture.Home;
                CellX = Mathf.Max(1, b.w / 2 - 1); CellZ = Mathf.Max(1, b.d / 2 - 1);
            }
            Clamp();
            Validate();
        }

        void Size(out int w, out int d)
        {
            var item = Held;
            w = item != null ? item.w : 1; d = item != null ? item.d : 1;
            if (item != null && Turned != item.turned) { int t = w; w = d; d = t; }
        }

        void Clamp()
        {
            var b = Furniture.Home;
            if (b == null) return;
            Size(out int w, out int d);
            CellX = Mathf.Clamp(CellX, 1, Mathf.Max(1, b.w - 1 - w));
            CellZ = Mathf.Clamp(CellZ, 1, Mathf.Max(1, b.d - 1 - d));
        }

        void Validate()
        {
            Valid = Furniture.CanPlaceAt(Key, CellX, CellZ, Turned, out string reason);
            var item = Held;
            // Standing exactly where it already is: nothing to confirm.
            if (Valid && item != null && item.x == CellX && item.z == CellZ && item.turned == Turned) reason = "Toque no chão para escolher outro lugar.";
            Reason = reason;
            ShowGhost();
            game.UI.RefreshDecor();
        }

        public bool Unchanged { get { var it = Held; return it != null && it.x == CellX && it.z == CellZ && it.turned == Turned; } }

        public void TapGround(Vector3 point)
        {
            if (!Active) return;
            var b = Furniture.Home;
            if (b == null) return;
            if (Key == "")
            {
                // Tapping a rug (it has no tap target of its own that sticks out) or an empty cell.
                string key = Furniture.KeyAt(b.placeId, Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
                if (key != null) Select(key);
                else game.UI.Toast("Toque em um móvel para pegá-lo.");
                return;
            }
            Size(out int w, out int d);
            CellX = Mathf.FloorToInt(point.x) - b.x - (w - 1) / 2;
            CellZ = Mathf.FloorToInt(point.z) - b.z - (d - 1) / 2;
            Clamp();
            Validate();
        }

        public void TapObject(Interactable it, Vector3 hitPoint)
        {
            if (!Active) return;
            var b = Furniture.Home;
            if (b == null) return;
            if (Key != "" || it.placeId != b.placeId) { TapGround(Key != "" ? hitPoint : it.focusPoint); return; }
            string key = Furniture.KeyAt(b.placeId, Mathf.FloorToInt(it.focusPoint.x), Mathf.FloorToInt(it.focusPoint.z));
            if (key == null) { game.UI.Toast("Esse não dá para mover."); return; }
            Select(key);
        }

        public void Rotate()
        {
            if (!Active || Key == "") return;
            Turned = !Turned;
            Clamp();
            Validate();
        }

        public void Confirm()
        {
            if (!Active || Key == "") return;
            if (Unchanged) { Select(""); return; }
            var result = Furniture.PlaceAt(Key, CellX, CellZ, Turned);
            if (!result.success) { game.UI.Toast(result.message); return; }
            Select("");
        }

        public bool CanStoreHeld(out string reason)
        {
            reason = "";
            if (Key == "") return false;
            if (HeldIsNew) { reason = "Já está guardado."; return false; }
            return Furniture.CanStore(Key, out reason);
        }

        public void StoreHeld()
        {
            if (!Active || Key == "") return;
            var result = Furniture.Store(Key);
            if (!string.IsNullOrEmpty(result.message)) game.UI.Toast(result.message);
            if (result.success) Select("");
        }

        /// <summary>Lets go of the piece in hand; with nothing in hand, leaves the mode.</summary>
        public void Back()
        {
            if (!Active) return;
            if (Key != "") Select(""); else End();
        }

        public void End()
        {
            if (!Active) return;
            Active = false;
            Key = "";
            ClearGhost();
            game.UI.HideDecor();
            game.Save();
            Resources.UnloadUnusedAssets();   // the meshes of the interiors that were replaced
        }

        // ------------------------------------------------------------------ the piece in hand

        void ClearGhost()
        {
            if (ghost != null) Object.Destroy(ghost);
            if (pad != null) Object.Destroy(pad);
            ghost = null; pad = null; padRenderer = null; ghostKey = "";
        }

        void ShowGhost()
        {
            var item = Held;
            var b = Furniture.Home;
            if (item == null || b == null) { ClearGhost(); return; }
            Size(out int w, out int d);
            if (ghost == null || ghostKey != Key || ghostTurned != Turned)
            {
                ClearGhost();
                ghostKey = Key; ghostTurned = Turned;
                ghost = new GameObject("DecorGhost");
                ghost.transform.SetParent(game.transform, false);
                FurnitureBuilder.PlaceType = "home";
                FurnitureBuilder.Build(ghost.transform, item.type, w, d, item.source != null ? item.source.owner : "", MaterialCache.Hex("#C8553D"), b.x + CellX + 0.37f, b.z + CellZ + 0.61f);
                foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pad = new GameObject("DecorPad");
                pad.transform.SetParent(game.transform, false);
                pad.AddComponent<MeshFilter>().sharedMesh = PadMesh(w - 0.06f, d - 0.06f);
                padRenderer = pad.AddComponent<MeshRenderer>();
                padRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                padRenderer.receiveShadows = false;
            }
            if (goodMat == null) goodMat = MaterialCache.GetTransparent(new Color(0.23f, 0.70f, 0.45f, 0.55f));
            if (badMat == null) badMat = MaterialCache.GetTransparent(new Color(0.88f, 0.34f, 0.42f, 0.6f));
            var centre = new Vector3(b.x + CellX + w * 0.5f, 0f, b.z + CellZ + d * 0.5f);
            // Held a little above the floor, so it reads as "in hand" and never fights with the piece's old spot.
            ghost.transform.position = centre + Vector3.up * 0.16f;
            pad.transform.position = centre + Vector3.up * 0.075f;
            padRenderer.sharedMaterial = Valid ? goodMat : badMat;
        }

        /// <summary>A flat slab of the footprint's size (its own mesh, so the pulse can scale it evenly).</summary>
        static Mesh PadMesh(float w, float d)
        {
            float x = w * 0.5f, z = d * 0.5f, y = 0.02f;
            var mesh = new Mesh { name = "DecorPad" };
            mesh.vertices = new[]
            {
                new Vector3(-x, y, -z), new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, y, -z),
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
