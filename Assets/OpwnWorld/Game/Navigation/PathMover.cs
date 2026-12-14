using System;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Walks a character along waypoints produced by the simulation's NavGrid. Shared by the player and NPC avatars.</summary>
    public class PathMover : MonoBehaviour
    {
        public float speed = 3f;
        public CharacterModel model;

        readonly List<Vector3> points = new List<Vector3>();
        int index;
        Action onArrive;

        public bool IsMoving { get; private set; }
        public Vector3 Destination => points.Count > 0 ? points[points.Count - 1] : transform.position;

        /// <summary>Starts walking to (x,z). Returns false when there is no walkable route.</summary>
        public bool MoveTo(WorldMap map, float x, float z, Action arrived = null)
        {
            var pos = transform.position;
            var path = map.FindPath(pos.x, pos.z, x, z);
            if (path == null || path.Count == 0) return false;
            points.Clear();
            // Skip the first waypoint (centre of the current cell) to avoid a small backwards step.
            for (int i = path.Count > 1 ? 1 : 0; i < path.Count; i++) points.Add(new Vector3(path[i].x, 0f, path[i].z));
            index = 0;
            onArrive = arrived;
            IsMoving = true;
            if (model != null) model.SetMoving(true, speed);
            return true;
        }

        public void Stop()
        {
            points.Clear();
            onArrive = null;
            if (IsMoving && model != null) model.SetMoving(false, 0f);
            IsMoving = false;
        }

        /// <summary>Height of the walkable surface at a point (set by the game once the world is built); null = flat ground.</summary>
        public static System.Func<float, float, float> Ground;

        static float GroundAt(float x, float z) => Ground != null ? Ground(x, z) : 0f;

        public void Teleport(float x, float z)
        {
            Stop();
            transform.position = new Vector3(x, GroundAt(x, z), z);
        }

        void Update()
        {
            if (!IsMoving) return;
            float budget = speed * Time.deltaTime;
            var pos = transform.position;
            while (budget > 0f && index < points.Count)
            {
                Vector3 to = points[index] - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist <= budget)
                {
                    pos = points[index];
                    budget -= dist;
                    index++;
                }
                else
                {
                    Vector3 dir = to / dist;
                    pos += dir * budget;
                    budget = 0f;
                    if (model != null) model.Face(dir);
                }
            }
            pos.y = GroundAt(pos.x, pos.z);
            transform.position = pos;
            if (index >= points.Count)
            {
                IsMoving = false;
                if (model != null) model.SetMoving(false, 0f);
                var cb = onArrive;
                onArrive = null;
                points.Clear();
                cb?.Invoke();
            }
        }
    }
}
