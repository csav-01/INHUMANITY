using System.Collections.Generic;
using UnityEngine;

// Shared obstruction samples keep individual horde searches inexpensive.
public sealed class HarborRoutes
{
    const float CellSize = .75f;
    const int SearchBudget = 2400;
    // Grid paths fit the widest follower: .47 m scaled by 1.09.
    public const float GridRadius = .52f;
    // Harbor streets are flat. Leave room for road trim and shallow thresholds.
    const float FootClearance = .09f;
    const float HeadClearance = 2.17f;
    static readonly float[] EscapeAngles = { 55, -55, 90, -90, 130, -130, 180 };
    static readonly float[] EscapeDistances = { .4f, .75f, 1.1f };
    readonly Dictionary<Vector2Int, bool> blocked = new Dictionary<Vector2Int, bool>();
    readonly Collider[] overlaps = new Collider[48];
    readonly RaycastHit[] hits = new RaycastHit[48];
    const int TrailCapacity = 128;
    sealed class PursuitTrail
    {
        public readonly List<Vector3> Points = new List<Vector3>(TrailCapacity);
        public Vector3 LastPosition;
        public float LastSample = float.NegativeInfinity;
    }
    readonly PursuitTrail playerTrail = new PursuitTrail();
    readonly PursuitTrail focusTrail = new PursuitTrail();
    readonly Vector3[] coverCorners = new Vector3[4];
    HumanNPC trackedFocus;
    float expires;
    static readonly Vector2Int[] Neighbors = {
        Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
        new Vector2Int(1, 1), new Vector2Int(1, -1),
        new Vector2Int(-1, 1), new Vector2Int(-1, -1)
    };

    static Vector2Int Cell(Vector3 point) =>
        new Vector2Int(Mathf.RoundToInt(point.x / CellSize), Mathf.RoundToInt(point.z / CellSize));

    static Vector3 Point(Vector2Int cell) => new Vector3(cell.x * CellSize, 0, cell.y * CellSize);

    static bool Solid(Collider collider) => collider && !collider.GetComponentInParent<PlayerZombie>() &&
        !collider.GetComponentInParent<HumanNPC>() && !collider.GetComponentInParent<HordeFollower>();

    int Overlap(Vector3 position, float radius)
    {
        position.y = FootClearance + radius;
        Vector3 top = position;
        top.y = HeadClearance - radius;
        return Physics.OverlapCapsuleNonAlloc(position, top, radius, overlaps,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    public bool CanStand(Vector3 position, float radius = GridRadius)
    {
        int count = Overlap(position, radius);
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++)
            if (Solid(overlaps[i])) return false;
        return true;
    }

    public bool CanStrike(Vector3 from, Vector3 to)
    {
        from.y = to.y = 1f;
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < .01f) return true;
        int count = Physics.SphereCastNonAlloc(from, .15f, delta / distance, hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Solid(hits[i].collider)) return false;
        return count < hits.Length;
    }

    public bool Clear(Vector3 from, Vector3 to, float radius = GridRadius)
    {
        if (!CanStand(to, radius)) return false;
        Vector3 delta = to - from;
        delta.y = 0;
        if (delta.sqrMagnitude < .0001f) return true;

        // Capsule casts omit initial overlaps. Allow leaving a contact in the
        // direction away from its surface so a wall touch cannot trap an actor.
        Vector3 heading = delta.normalized;
        int count = Overlap(from, radius);
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Collider obstacle = overlaps[i];
            if (!Solid(obstacle)) continue;
            Vector3 center = from;
            center.y = Mathf.Clamp(obstacle.bounds.center.y, FootClearance + radius, HeadClearance - radius);
            Vector3 closest = obstacle is MeshCollider mesh && !mesh.convex
                ? obstacle.ClosestPointOnBounds(center) : obstacle.ClosestPoint(center);
            Vector3 outward = center - closest;
            outward.y = 0;
            if (outward.sqrMagnitude < .0001f || Vector3.Dot(heading, outward.normalized) < -.02f)
                return false;
        }
        return Sweep(from, to, radius, count);
    }

    bool Sweep(Vector3 from, Vector3 to, float radius = GridRadius, int startOverlapCount = 0)
    {
        Vector3 delta = to - from;
        delta.y = 0;
        float distance = delta.magnitude;
        if (distance < .01f) return true;
        from.y = FootClearance + radius;
        Vector3 top = from;
        top.y = HeadClearance - radius;
        int count = Physics.CapsuleCastNonAlloc(from, top, radius, delta / distance, hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (!Solid(hit.collider)) continue;
            // Clear already checked whether the actor can leave these contacts.
            if (hit.distance <= .01f && System.Array.IndexOf(overlaps, hit.collider, 0, startOverlapCount) >= 0)
                continue;
            return false;
        }
        return count < hits.Length;
    }

    bool Walkable(Vector2Int cell)
    {
        if (!blocked.TryGetValue(cell, out bool occupied))
        {
            Vector3 point = Point(cell);
            occupied = !HasGround(point) || !CanStand(point);
            blocked[cell] = occupied;
        }
        return !occupied;
    }

    static bool HasGround(Vector3 point)
    {
        point.y = .12f;
        return Physics.Raycast(point, Vector3.down, .7f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    public bool TryEscape(Vector3 position, Vector3 destination, Vector3 blockedHeading, float radius,
        out Vector3 escape)
    {
        escape = position;
        // A disconnected route in open ground needs another search, not a sidestep.
        if (blockedHeading == Vector3.zero && CanStand(position, radius + .1f)) return false;
        Vector3 heading = blockedHeading != Vector3.zero ? blockedHeading : destination - position;
        heading.y = 0;
        if (heading.sqrMagnitude < .0001f) return false;

        // Near corners a short move can clear the collider even when no nearby
        // grid point is reachable from the starting contact.
        foreach (float angle in EscapeAngles)
        {
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * heading.normalized;
            foreach (float distance in EscapeDistances)
            {
                Vector3 point = position + direction * distance;
                if (!HasGround(point) || !Clear(position, point, radius)) continue;
                escape = point;
                return true;
            }
        }
        return false;
    }

    static float Distance(Vector3 first, Vector3 second)
    {
        Vector3 delta = second - first;
        delta.y = 0;
        return delta.magnitude;
    }

    public void RecordPlayerPosition(Vector3 position) => RecordPosition(playerTrail, position);

    public void RecordFocusPosition(HumanNPC target)
    {
        if (trackedFocus != target)
        {
            trackedFocus = target;
            focusTrail.Points.Clear();
            focusTrail.LastSample = float.NegativeInfinity;
        }
        if (target) RecordPosition(focusTrail, target.transform.position);
    }

    void RecordPosition(PursuitTrail trail, Vector3 position)
    {
        float now = Time.fixedTime;
        if (now == trail.LastSample) return;
        position.y = 0;
        if (Distance(trail.LastPosition, position) > 3f || now - trail.LastSample > 1f)
            trail.Points.Clear();
        trail.LastPosition = position;
        trail.LastSample = now;
        var points = trail.Points;

        if (points.Count > 0 && Distance(points[points.Count - 1], position) < .55f) return;
        if (!CanStand(position))
        {
            // Save a nearby point if the target can fit closer to a wall than a follower.
            bool found = false;
            foreach (var offset in Neighbors)
            {
                Vector3 candidate = position + new Vector3(offset.x, 0, offset.y).normalized * .34f;
                if (!CanStand(candidate) || !CanStrike(candidate, position)) continue;
                position = candidate;
                found = true;
                break;
            }
            if (!found) return;
        }
        if (points.Count == TrailCapacity) points.RemoveAt(0);
        points.Add(position);
    }

    public bool TryFindPursuitTrail(Vector3 origin, List<Vector3> path, Vector3 blockedHeading,
        float radius, bool focusedAttack)
    {
        var points = (focusedAttack ? focusTrail : playerTrail).Points;
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Vector3 point = points[i];
            Vector3 delta = point - origin;
            delta.y = 0;
            // The actor has already reached this part of the trail.
            if (delta.sqrMagnitude < .35f * .35f) break;
            if (blockedHeading != Vector3.zero && (delta.sqrMagnitude < .65f * .65f ||
                Vector3.Dot(delta.normalized, blockedHeading) >= .8f)) continue;
            if (!Clear(origin, point, radius)) continue;

            path.Clear();
            path.Add(point);
            for (int j = i + 1; j < points.Count; j++)
            {
                if (!Clear(path[path.Count - 1], points[j], radius)) break;
                path.Add(points[j]);
            }
            return true;
        }
        return false;
    }

    public bool TryDetourAroundCover(Vector3 origin, Vector3 destination, List<Vector3> path,
        Vector3 blockedHeading, float arrivalDistance, float radius)
    {
        origin.y = destination.y = 1f;
        Vector3 heading = destination - origin;
        float distance = heading.magnitude;
        if (distance < .01f) return false;
        int count = Physics.SphereCastNonAlloc(origin, .15f, heading / distance, hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider cover = null;
        float coverDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.distance >= coverDistance || !Solid(hit.collider)) continue;
            cover = hit.collider;
            coverDistance = hit.distance;
        }
        if (!cover) return false;

        Bounds bounds = cover.bounds;
        bounds.Expand((radius + .18f) * 2f);
        coverCorners[0] = new Vector3(bounds.min.x, origin.y, bounds.min.z);
        coverCorners[1] = new Vector3(bounds.min.x, origin.y, bounds.max.z);
        coverCorners[2] = new Vector3(bounds.max.x, origin.y, bounds.max.z);
        coverCorners[3] = new Vector3(bounds.max.x, origin.y, bounds.min.z);

        // Look for a clear approach from either end of the blocking collider.
        // Rays alone can fit through gaps that the follower's body cannot.
        float best = float.PositiveInfinity;
        int first = -1, last = -1;
        Vector3 attackPoint = destination;
        void Consider(int start, int end, float travel)
        {
            Vector3 point = coverCorners[end];
            Vector3 toward = destination - point;
            float remaining = toward.magnitude;
            float step = Mathf.Max(0f, remaining - arrivalDistance);
            float total = travel + step;
            if (total >= best) return;
            Vector3 approach = point + toward.normalized * step;
            if (!HasGround(approach) || !Clear(point, approach, radius) || !CanStrike(approach, destination)) return;
            best = total;
            first = start;
            last = end;
            attackPoint = approach;
        }

        for (int i = 0; i < coverCorners.Length; i++)
        {
            Vector3 move = coverCorners[i] - origin;
            if (move.sqrMagnitude < .18f * .18f || Vector3.Dot(move.normalized, blockedHeading) >= .8f ||
                !HasGround(coverCorners[i]) || !Clear(origin, coverCorners[i], radius)) continue;
            float travel = move.magnitude;
            Consider(i, i, travel);
            for (int direction = 1; direction <= 3; direction += 2)
            {
                int next = (i + direction) % coverCorners.Length;
                if (HasGround(coverCorners[next]) && Clear(coverCorners[i], coverCorners[next], radius))
                    Consider(i, next, travel + Distance(coverCorners[i], coverCorners[next]));
            }
        }
        if (first < 0) return false;

        path.Clear();
        path.Add(coverCorners[first]);
        if (first != last) path.Add(coverCorners[last]);
        if (Distance(path[path.Count - 1], attackPoint) > .02f) path.Add(attackPoint);
        return true;
    }

    public bool Find(Vector3 origin, Vector3 destination, List<Vector3> path, Vector3 blockedHeading, float arrivalDistance, float radius)
    {
        path.Clear();
        if (Time.time >= expires)
        {
            blocked.Clear();
            expires = Time.time + .5f;
        }
        Vector2Int start = Cell(origin);
        bool goalOpen = CanStand(destination);
        bool recovering = blockedHeading != Vector3.zero;
        var frontier = new SortedSet<(float priority, int sequence, Vector2Int cell)>();
        var costs = new Dictionary<Vector2Int, float>();
        var parents = new Dictionary<Vector2Int, Vector2Int?>();
        var visited = new HashSet<Vector2Int>();
        int sequence = 0;

        // Favor getting around the current obstruction over scanning the
        // whole district when several followers need a route in one frame.
        float Estimate(Vector3 point) => Distance(point, destination) * 1.2f;

        void Seed(Vector2Int cell)
        {
            Vector3 point = Point(cell);
            Vector3 direction = point - origin;
            direction.y = 0;
            if (recovering && (direction.sqrMagnitude < .25f * .25f ||
                Vector3.Dot(direction.normalized, blockedHeading) >= .8f)) return;
            if (!Walkable(cell) || !Clear(origin, point, radius)) return;
            costs[cell] = direction.magnitude;
            parents[cell] = null;
            frontier.Add((costs[cell] + Estimate(point), sequence++, cell));
        }

        Seed(start);
        foreach (var direction in Neighbors) Seed(start + direction);

        Vector2Int? closest = null;
        bool reachedGoal = false;
        bool exactGoal = false;
        float best = recovering ? float.PositiveInfinity : Distance(origin, destination) - .16f;
        while (frontier.Count > 0 && visited.Count < SearchBudget)
        {
            var entry = frontier.Min;
            frontier.Remove(entry);
            Vector2Int cell = entry.cell;
            if (!visited.Add(cell)) continue;
            Vector3 point = Point(cell);
            float remaining = Distance(point, destination);
            if (remaining < best)
            {
                best = remaining;
                closest = cell;
            }
            exactGoal = goalOpen && remaining < 2.25f && Clear(point, destination);
            reachedGoal = exactGoal || (remaining < arrivalDistance && CanStrike(point, destination));
            if (reachedGoal)
            {
                closest = cell;
                break;
            }

            foreach (var direction in Neighbors)
            {
                Vector2Int next = cell + direction;
                if (visited.Contains(next) || !Walkable(next)) continue;
                bool diagonal = direction.x != 0 && direction.y != 0;
                // The capsule sweep checks diagonal clearance continuously.
                if (!Sweep(point, Point(next))) continue;
                float distance = costs[cell] + CellSize * (diagonal ? 1.414214f : 1f);
                if (costs.TryGetValue(next, out float previous) && previous <= distance) continue;
                costs[next] = distance;
                parents[next] = cell;
                frontier.Add((distance + Estimate(Point(next)), sequence++, next));
            }
        }
        if (exactGoal) path.Add(destination);
        for (var cell = closest; cell.HasValue; cell = parents[cell.Value]) path.Add(Point(cell.Value));
        path.Reverse();
        return reachedGoal;
    }
}
