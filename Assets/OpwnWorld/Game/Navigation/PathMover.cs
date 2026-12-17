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
        public float paceFactor = 1f;
        public CharacterModel model;

        readonly List<Vector3> points = new List<Vector3>();
        int index;
        float pace;
        float afterWaypoint;
        public int MetresLeft
        {
            get
            {
                if(!IsMoving || index>=points.Count) return 0;
                var to=points[index]-transform.position;
                to.y=0;
                return Mathf.CeilToInt(Mathf.Max(0,afterWaypoint)+to.magnitude);
            }
        }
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
            afterWaypoint=0;
            for(int i=1;i<points.Count;i++) afterWaypoint+=Vector3.Distance(points[i-1],points[i]);
            index = 0;
            onArrive = arrived;
            IsMoving = true;
            if (model != null) model.SetMoving(true, pace);
            return true;
        }

        public void Stop()
        {
            pace = 0f;
            points.Clear();
            onArrive = null;
            if (IsMoving && model != null) model.SetMoving(false, 0f);
            IsMoving = false;
        }

        /// <summary>Height of the walkable surface at a point (set by the game once the world is built); null = flat ground.</summary>
        public static System.Func<float, float, float> Ground;

        static float GroundAt(float x, float z) => Ground != null ? Ground(x, z) : 0f;

        // Direct steering uses the same walkable cells as tap navigation, without running A* every frame.
        public void Steer(NavGrid grid, Vector3 direction)
        {
            if (points.Count > 0) Stop();
            var pos = transform.position;
            var start = pos;
            pace = Mathf.MoveTowards(pace, speed * Mathf.Clamp01(direction.magnitude), 13f * Time.deltaTime);
            var delta = direction.normalized * (pace * Mathf.Min(Time.deltaTime, 0.2f));
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.12f));
            delta /= steps;
            for (int i = 0; i < steps; i++)
            {
                // Resolve axes separately to slide along walls without crossing a blocked corner.
                if (grid.Walkable(Mathf.FloorToInt(pos.x + delta.x), Mathf.FloorToInt(pos.z))) pos.x += delta.x;
                if (grid.Walkable(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.z + delta.z))) pos.z += delta.z;
            }
            var travel = pos - start;
            IsMoving = travel.sqrMagnitude > 0.0000001f;
            if (model != null)
            {
                model.SetMoving(IsMoving, travel.magnitude / Mathf.Max(.001f, Time.deltaTime));
                if (IsMoving) model.Face(travel.normalized);
            }
            pos.y = GroundAt(pos.x, pos.z);
            transform.position = pos;
        }

        public void Teleport(float x, float z)
        {
            Stop();
            transform.position = new Vector3(x, GroundAt(x, z), z);
        }

        void Update()
        {
            if (!IsMoving || points.Count == 0) return;
            if (Time.deltaTime <= 0f) return;
            var remaining = points[index] - transform.position;
            remaining.y = 0;
            float distance = remaining.magnitude;
            float cruise = speed * paceFactor;
            float exit = 0f;
            if(index+1<points.Count)
            {
                var next = points[index+1]-points[index];
                float alignment = Vector3.Dot(remaining.normalized,next.normalized);
                exit = cruise*Mathf.Lerp(.28f,1f,(alignment+1f)*.5f);
            }
            // Brake before a turn while keeping the original walkable polyline.
            float desired = Mathf.Min(cruise,Mathf.Max(.28f,Mathf.Sqrt(exit*exit+20f*distance)));
            pace = Mathf.MoveTowards(pace, desired, (desired<pace?14f:10f)*Time.deltaTime);
            if (model != null) model.SetMoving(true, pace);
            float budget = pace * Time.deltaTime;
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
                    if(index<points.Count) afterWaypoint-=Vector3.Distance(points[index-1],points[index]);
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
                pace = 0f;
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
