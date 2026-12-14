using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Lives on the world root and owns what one built world generated besides its combined meshes (which own
    /// themselves through <see cref="CombinedMesh"/>): the color atlas texture and material. Destroying the world
    /// root frees them; nothing here is static, so several worlds can exist or be rebuilt.
    /// </summary>
    public class WorldResources : MonoBehaviour
    {
        public ColorAtlas atlas;
        /// <summary>Unlit material of the night overlays (lit windows, lamps); may be null.</summary>
        public Material glow;
        /// <summary>Same, with a soft round falloff (pools of light on the ground); may be null.</summary>
        public Material glowSoft;

        void Awake() { enabled = false; }

        void OnDestroy()
        {
            if (atlas != null) atlas.Destroy();
            atlas = null;
            if (glow != null) Destroy(glow);
            glow = null;
            if (glowSoft != null) Destroy(glowSoft);
            glowSoft = null;
        }
    }
}
