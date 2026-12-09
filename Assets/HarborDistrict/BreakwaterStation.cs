using System;
using UnityEngine;

public sealed class BreakwaterStation : MonoBehaviour
{
    Transform door, supplies;
    Vector3 closedPosition, closedScale, doorwayCenter, doorwayHalfSize;
    float panelTop, openAmount;
    Renderer[] doorRenderers;
    Collider[] doorColliders;
    readonly Collider[] doorwayContacts = new Collider[32];
    Light sun;
    float dayAngle;
    bool open, carrying, panelVisible = true;
    public bool HasDressing => carrying;
    public string Prompt { get; private set; }

    public void Initialize()
    {
        door = GameObject.Find("Station sliding door")?.transform;
        supplies = GameObject.Find("Medical supply case")?.transform;
        sun = RenderSettings.sun;
        if (door) MeasureDoor();
        InstallSign();
    }

    public static void InstallSign()
    {
        var fascia = GameObject.Find("Station fascia");
        if (fascia && !fascia.transform.Find("Breakwater lettering"))
        {
            var sign = new GameObject("Breakwater lettering");
            Vector3 point = fascia.transform.position + Vector3.back * .27f;
            if (fascia.TryGetComponent<Renderer>(out var renderer)) point.z = renderer.bounds.min.z - .02f;
            sign.transform.position = point;
            sign.transform.SetParent(fascia.transform, true);
            var letters = sign.AddComponent<TextMesh>();
            letters.text = "BREAKWATER   /   SUPPLY";
            letters.anchor = TextAnchor.MiddleCenter;
            letters.characterSize = .13f;
            letters.fontSize = 48;
            letters.color = new Color(1, .91f, .73f);
        }
    }

    void MeasureDoor()
    {
        closedPosition = door.localPosition;
        closedScale = door.localScale;
        doorRenderers = Array.FindAll(door.GetComponentsInChildren<Renderer>(), renderer => renderer.enabled);
        doorColliders = Array.FindAll(door.GetComponentsInChildren<Collider>(), collider => collider.enabled);

        var panel = new Bounds(Vector3.zero, Vector3.zero);
        bool initialized = false;
        foreach (var renderer in doorRenderers)
        {
            Bounds bounds = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                Vector3 local = door.InverseTransformPoint(renderer.transform.TransformPoint(point));
                if (initialized) panel.Encapsulate(local);
                else { panel = new Bounds(local, Vector3.zero); initialized = true; }
            }
        }
        if (!initialized) panel = new Bounds(Vector3.zero, Vector3.one);

        panelTop = panel.max.y;
        doorwayCenter = door.TransformPoint(panel.center);
        Vector3 scale = door.lossyScale;
        doorwayHalfSize = Vector3.Scale(panel.extents,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) + new Vector3(.1f, .04f, .15f);
    }

    bool DoorwayOccupied()
    {
        int count = Physics.OverlapBoxNonAlloc(doorwayCenter, doorwayHalfSize, doorwayContacts,
            door.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var collider = doorwayContacts[i];
            if (collider.GetComponentInParent<PlayerZombie>() || collider.GetComponentInParent<HordeFollower>() ||
                collider.GetComponentInParent<HumanNPC>()) return true;
        }
        return count == doorwayContacts.Length;
    }

    void MoveDoor()
    {
        if (!open && openAmount > 0 && DoorwayOccupied()) open = true;
        float amount = Mathf.MoveTowards(openAmount, open ? 1f : 0f, Time.deltaTime * 2.5f);
        if (amount == openAmount) return;
        openAmount = amount;

        // Roll the panel up in its own doorway and hold its top edge in place.
        float height = Mathf.Max(.01f, 1f - amount);
        door.localScale = new Vector3(closedScale.x, closedScale.y * height, closedScale.z);
        door.localPosition = closedPosition + door.localRotation *
            (Vector3.up * (panelTop * closedScale.y * (1f - height)));

        bool visible = amount < 1f;
        if (visible == panelVisible) return;
        panelVisible = visible;
        foreach (var renderer in doorRenderers) if (renderer) renderer.enabled = visible;
        foreach (var collider in doorColliders) if (collider) collider.enabled = visible;
    }

    public bool Tick(InhumanityGame game)
    {
        dayAngle += Time.deltaTime * .65f;
        if (sun)
        {
            float elevation = Mathf.Sin((32 + dayAngle) * Mathf.Deg2Rad);
            sun.transform.rotation = Quaternion.Euler(32 + dayAngle, -48, 0);
            sun.intensity = Mathf.Lerp(.13f, 1.25f, Mathf.SmoothStep(0, 1, Mathf.Clamp01(elevation * 2)));
            RenderSettings.fogColor = Color.Lerp(new Color(.16f, .21f, .30f), new Color(.66f, .70f, .72f), Mathf.Clamp01(elevation * 2));
        }
        Prompt = string.Empty;
        if (carrying && game.Pressed(InhumanityGame.DressingAction) && game.player.health < 100)
        {
            game.player.health = Mathf.Min(100, game.player.health + 35);
            carrying = false;
            game.Notify("Used field dressing");
        }

        Vector3 player = game.player.transform.position;
        if (door)
        {
            MoveDoor();
            if (Vector3.Distance(player, doorwayCenter) < 3.5f && HarborMission.CanUseFrom(player, doorwayCenter, door))
            {
                if (open && DoorwayOccupied())
                {
                    Prompt = "Step clear of the doorway to close it.";
                    return false;
                }

                Prompt = game.InteractionLabel(open ? "Close supply door" : "Open supply door");
                if (!game.Pressed(InhumanityGame.InteractAction)) return false;
                open = !open;
                return true;
            }
        }

        if (!supplies || Vector3.Distance(player, supplies.position) >= 3f ||
            !HarborMission.CanUseFrom(player, supplies.position, supplies)) return false;
        Prompt = game.InteractionLabel("Collect field dressing");
        if (!game.Pressed(InhumanityGame.InteractAction)) return false;
        carrying = true;
        foreach (var renderer in supplies.GetComponents<Renderer>()) renderer.material.color = new Color(.48f, .48f, .45f);
        supplies = null;
        game.Notify("Field dressing collected");
        return true;
    }
}
