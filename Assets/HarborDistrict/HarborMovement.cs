using System.Collections.Generic;
using UnityEngine;

// Route and progress state belong to one actor. Survivors and followers use
// the same collision queries even though they apply movement differently.
public sealed class HarborMovement
{
    List<Vector3> route = new List<Vector3>();
    List<Vector3> replacement = new List<Vector3>();
    int waypoint;
    float nextRoute;
    Vector3 routeGoal;
    Vector3 progressOrigin;
    float progressAt;
    Vector3 lastHeading;
    Vector3 blockedHeading;
    bool escaping;

    public void Reset()
    {
        route.Clear();
        waypoint = 0;
        nextRoute = 0;
        progressAt = 0;
        escaping = false;
        lastHeading = blockedHeading = Vector3.zero;
    }

    public Vector3 Steering(HarborRoutes routes, Vector3 position, Vector3 destination, float retryDelay,
        bool followingPlayer = false, float arrivalDistance = 0f, float radius = HarborRoutes.GridRadius,
        bool focusedAttack = false)
    {
        destination.y = position.y;
        float now = Time.time;
        if (progressAt == 0)
        {
            progressOrigin = position;
            progressAt = now + .55f;
        }
        else if (now >= progressAt)
        {
            Vector3 displacement = position - progressOrigin;
            displacement.y = 0;
            if (lastHeading != Vector3.zero && displacement.sqrMagnitude < .12f * .12f)
            {
                blockedHeading = lastHeading;
                route.Clear();
                waypoint = 0;
                escaping = false;
                nextRoute = now;
            }
            progressOrigin = position;
            progressAt = now + .55f;
        }

        while (waypoint < route.Count)
        {
            float remaining = FlatDelta(position, route[waypoint]).sqrMagnitude;
            if (remaining > .16f * .16f) break;
            // Keep steering to a tight corner until the next leg is visible.
            if (remaining > .025f * .025f && waypoint + 1 < route.Count &&
                !routes.Clear(position, route[waypoint + 1], radius)) break;
            waypoint++;
            escaping = false;
            blockedHeading = Vector3.zero;
        }

        // Keep the first detour waypoint after a stall, even when the direct
        // route probe still reports a clear line.
        if (!escaping && blockedHeading == Vector3.zero && routes.Clear(position, destination, radius))
        {
            route.Clear();
            waypoint = 0;
            return Remember(destination - position);
        }

        bool usable = waypoint < route.Count && routes.Clear(position, route[waypoint], radius);
        if (now >= nextRoute && (!usable || (!escaping && (routeGoal - destination).sqrMagnitude > 2.5f * 2.5f)))
        {
            bool reachedGoal = !usable && focusedAttack &&
                routes.TryDetourAroundCover(position, destination, replacement, blockedHeading, arrivalDistance, radius);
            if (!reachedGoal && !usable && (followingPlayer || focusedAttack))
                reachedGoal = routes.TryFindPursuitTrail(position, replacement, blockedHeading, radius, focusedAttack);
            if (!reachedGoal)
                reachedGoal = routes.Find(position, destination, replacement, blockedHeading, arrivalDistance, radius);

            bool escapeFound = false;
            if (!reachedGoal && !usable && (replacement.Count == 0 || blockedHeading != Vector3.zero))
            {
                Vector3 escapeHeading = blockedHeading;
                if (focusedAttack && escapeHeading == Vector3.zero && !routes.CanStrike(position, destination))
                    escapeHeading = (destination - position).normalized;
                if (routes.TryEscape(position, destination, escapeHeading, radius, out var escape))
                {
                    replacement.Clear();
                    replacement.Add(escape);
                    escapeFound = true;
                }
            }

            // Keep a valid detour when a new search returns only a partial path.
            if (reachedGoal || !usable)
            {
                var previous = route;
                route = replacement;
                replacement = previous;
                waypoint = 0;
                escaping = escapeFound;
                usable = route.Count > 0;
            }
            if (!usable) blockedHeading = Vector3.zero;
            routeGoal = destination;
            nextRoute = now + retryDelay;
        }

        if (!usable) return Remember(Vector3.zero);
        if (!escaping && blockedHeading == Vector3.zero)
        {
            // Skip reachable grid corners to avoid hugging an obstacle edge.
            for (int i = Mathf.Min(waypoint + 3, route.Count - 1); i > waypoint; i--)
            {
                if (!routes.Clear(position, route[i], radius)) continue;
                waypoint = i;
                break;
            }
        }
        return Remember(FlatDelta(position, route[waypoint]));
    }

    Vector3 Remember(Vector3 steering)
    {
        lastHeading = steering.normalized;
        return steering;
    }

    static Vector3 FlatDelta(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        delta.y = 0;
        return delta;
    }
}
