using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Marks an object produced by <see cref="MeshCombiner"/> and owns its generated mesh: destroying the object
    /// (or any parent, e.g. the world root) frees the mesh too.
    /// </summary>
    public class CombinedMesh : MonoBehaviour
    {
        public Mesh mesh;
        public int triangles;
        public int vertices;

        void Awake() { enabled = false; }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            mesh = null;
        }
    }
}
