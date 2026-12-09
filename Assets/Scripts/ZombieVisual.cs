using UnityEngine;

public class ZombieVisual : MonoBehaviour
{
    public Transform leftArm, rightArm, leftLeg, rightLeg;
    float phase, stride, punchTime, pursuitSpeed;
    Vector3 last, rest;
    bool built, infected, maleAppearance;
    float hurtTime;
    Transform rig, headAndJacket;
    Vector3 headTop;

    public Vector3 HealthBarAnchor => headAndJacket
        ? headAndJacket.TransformPoint(headTop) + Vector3.up * .16f
        : transform.position + Vector3.up * 2.15f;
    Transform guardWeapon, muzzle;
    GameObject muzzleFlash;
    float guardAim, recoilUntil, guardHoldUntil;
    bool guardAiming, guardAlert, launcherEquipped;
    Material guardPropMaterial;
    LineRenderer guardTracer;

    public void BuildAppearance(int identity, int role, bool hero, bool male=false)
    {
        if (built && (!hero || male==maleAppearance)) return;
        var joints=VoxelCharacterArt.Apply(transform,identity,role,hero,male);
        headAndJacket = joints[0];
        rig = headAndJacket.parent;
        headTop = Vector3.up * headAndJacket.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
        leftArm=joints[1]; rightArm=joints[2]; leftLeg=joints[3]; rightLeg=joints[4];
        built=true;
        maleAppearance=male;
        infected=hero;
    }

    public void Infect()
    {
        infected=true;
        guardAiming = false;
        guardAlert = false;
        if (guardWeapon) guardWeapon.gameObject.SetActive(false);
        VoxelCharacterArt.SetInfected(transform,true);
    }

    public void ClearGuardProp()
    {
        if (guardWeapon)
        {
            guardWeapon.gameObject.SetActive(false);
            Destroy(guardWeapon.gameObject);
        }
        guardWeapon = null;
        launcherEquipped = false;
        guardTracer = null;
        guardAiming = false;
        guardAlert = false;
        guardAim = 0f;
        recoilUntil = 0f;
        guardHoldUntil = 0f;
    }

    public void EquipGuardProp(LineRenderer tracer, bool rocket = false)
    {
        if (!rightArm) return;
        guardTracer = tracer;
        launcherEquipped = rocket;
        guardWeapon = new GameObject(rocket ? "Rocket launcher" : "Guard sidearm").transform;
        guardWeapon.SetParent(rightArm,false);
        var hand = rightArm.GetComponent<MeshFilter>().sharedMesh.bounds;
        guardWeapon.localPosition = new Vector3(hand.center.x+.10f,hand.min.y+.06f,.07f);
        guardWeapon.localRotation = Quaternion.Euler(90,0,0);
        // Keep the prop independent from editable uniform textures and tints.
        if (!guardPropMaterial) guardPropMaterial = new Material(Resources.Load<Shader>("InhumanityVoxel"));
        var material = guardPropMaterial;
        var prop = new VoxelCharacterArt.Part(Vector3.zero,1);
        var dark = new Color(.21f,.26f,.31f);
        var steel = new Color(.59f,.69f,.75f);
        if (rocket)
        {
            prop.Box(new Vector3(0,.13f,.23f),new Vector3(.26f,.26f,1.05f),dark,.035f,0);
            prop.Box(new Vector3(0,.13f,.71f),new Vector3(.34f,.34f,.22f),new Color(.85f,.45f,.16f),.025f,0);
            prop.Box(new Vector3(0,-.04f,.16f),new Vector3(.16f,.22f,.19f),steel,.02f,0);
        }
        else
        {
            prop.Box(new Vector3(0,.065f,.23f),new Vector3(.22f,.17f,.60f),dark,.027f,0);
            prop.Box(new Vector3(0,.16f,.235f),new Vector3(.23f,.10f,.63f),steel,.025f,0);
            prop.Box(new Vector3(0,-.075f,.04f),new Vector3(.17f,.25f,.19f),dark,.02f,0);
            prop.Box(new Vector3(0,.105f,.56f),new Vector3(.17f,.15f,.075f),new Color(.84f,.54f,.25f),.014f,0);
        }
        AttachGuardMesh(guardWeapon,"Weapon mesh",prop,material);
        muzzle = new GameObject("Tracer origin").transform;
        muzzle.SetParent(guardWeapon,false);
        muzzle.localPosition = new Vector3(0,.11f,rocket ? .84f : .60f);
        var flash = new VoxelCharacterArt.Part(Vector3.zero,1);
        flash.Box(new Vector3(0,0,.11f),new Vector3(.32f,.28f,.38f),new Color(1,.78f,.30f),.065f,0);
        muzzleFlash = AttachGuardMesh(muzzle,"Muzzle flash",flash,material);
        muzzleFlash.SetActive(false);
        guardWeapon.gameObject.SetActive(rocket);
    }

    static GameObject AttachGuardMesh(Transform parent,string name,VoxelCharacterArt.Part part,Material material)
    {
        var meshObject = new GameObject(name);
        meshObject.transform.SetParent(parent,false);
        meshObject.AddComponent<MeshFilter>().sharedMesh = part.Finish();
        meshObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return meshObject;
    }

    public Vector3 GuardMuzzle(Vector3 fallback) => muzzle ? muzzle.position : fallback;
    public void AimGuard(bool aiming) => guardAiming = aiming;
    public void AlertGuard(bool alert) => guardAlert = alert;
    public void FireGuard()
    {
        recoilUntil = Time.time+.19f;
        guardHoldUntil = Time.time+.37f;
    }

    void OnDestroy()
    {
        if (guardPropMaterial) Destroy(guardPropMaterial);
    }

    public void Flinch() => hurtTime=.26f;

    void Start()
    {
        rest=transform.localPosition;
        last=transform.parent.position;
        phase=Mathf.Repeat(last.x*.61f+last.z*.29f,2*Mathf.PI);
        if(GetComponentInParent<PlayerZombie>()) BuildAppearance(0,0,true,InhumanityGame.Instance && InhumanityGame.Instance.MaleCharacter);
    }

    public void Punch() { punchTime = .32f; }

    public void SetPursuitSpeed(float speed) => pursuitSpeed = speed;

    void LateUpdate()
    {
        Vector3 position = transform.parent.position;
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        Vector3 delta = position - last;
        last = position;
        delta.y = 0;
        // A blocked follower still runs in place while driving toward its goal.
        float speed = Mathf.Min(8, Mathf.Max(delta.magnitude / dt, pursuitSpeed));
        stride = Mathf.MoveTowards(stride,Mathf.Clamp01(speed / 4),6*dt);
        phase += speed * 2.6f * dt;
        float swing = Mathf.Sin(phase) * stride * 32;
        transform.localPosition = rest + Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * stride * .045f);
        hurtTime=Mathf.Max(0,hurtTime-dt);
        if(rig) rig.localRotation=Quaternion.Euler(hurtTime*25,0,Mathf.Sin(phase)*stride*(infected?3f:1.5f));
        if (leftLeg) leftLeg.localRotation = Quaternion.Euler(swing,0,0);
        if (rightLeg) rightLeg.localRotation = Quaternion.Euler(-swing,0,0);
        if (leftArm) leftArm.localRotation = Quaternion.Euler(-swing*.62f-(infected?18f:0),0,0);
        punchTime = Mathf.Max(0,punchTime-dt);
        float extension = Mathf.Sin(Mathf.PI * Mathf.Pow(1-punchTime/.32f,.56f));
        if (rightArm)
        {
            float runningPose = swing*.62f - (infected?13f:0)-96*extension;
            bool aimRaised = guardAiming || (guardAlert && Time.time < guardHoldUntil);
            float aimTarget = aimRaised ? 1f : guardAlert || launcherEquipped ? .48f : 0f;
            guardAim = Mathf.MoveTowards(guardAim,aimTarget,dt*(aimRaised?5:3.5f));
            float recoil = Mathf.Clamp01((recoilUntil-Time.time)/.19f);
            float aim = Mathf.SmoothStep(0,1,guardAim);
            rightArm.localRotation = Quaternion.Euler(Mathf.Lerp(runningPose,-90f-19f*recoil,aim),0,0);
            if (guardWeapon)
            {
                guardWeapon.gameObject.SetActive(!infected && (launcherEquipped || guardAim > .12f));
                muzzleFlash.SetActive(recoil > .33f);
                if (guardTracer && guardTracer.enabled)
                    guardTracer.SetPosition(0,muzzle.position);
            }
        }
    }
}
