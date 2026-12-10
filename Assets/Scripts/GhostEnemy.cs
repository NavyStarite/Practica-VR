using UnityEngine;

public class GhostEnemy : EnemyBase
{
    [Header("Ghost movement")]
    public float speed = 2.2f;
    public float hoverHeight = 1.1f;
    public float approachRadius = 7f;
    public float arrivedRadius = 2f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 2f;
    public float verticalSpeed = 2f;
    public float stopDistance = 0.5f;

    [Header("Sound")]
    public float stabMinInterval = 8f;
    public float stabMaxInterval = 20f;
    [Range(0f, 1f)] public float stabChance = 0.8f;
    public float nearDistance = 7f;
    public float nearFullVolumeDistance = 3.5f;
    [Range(0f, 1f)] public float nearVolume = 0.8f;

    [Header("Look")]
    public Shader galaxyShader;
    public Shader voidShader;
    public bool galaxyBody = true;
    public bool voidEyes = true;
    public bool cape = true;

    float bobPhase;
    float spawnAltitude;
    float floorY;
    bool floorKnown;
    float nextStab;
    AudioSource nearSource;

    static Material galaxyMaterial, voidMaterial;

    protected override void Awake()
    {
        base.Awake();
        bobPhase = Random.value * 6.2832f;
        foreach (var c in GetComponentsInChildren<Collider>()) c.isTrigger = true;

        var hp = PlayerHealth.Instance;
        if (hp != null) FloorUnder(hp);
        else { floorY = transform.position.y - hoverHeight; floorKnown = true; }
        spawnAltitude = Mathf.Max(0.3f, Center.y - floorY);
        nextStab = Time.time + Random.Range(stabMinInterval * 0.3f, stabMaxInterval);

        ApplyLook();
        if (cape)
        {
            var c = GetComponent<GhostCape>();
            if (c == null) c = gameObject.AddComponent<GhostCape>();
            if (!c.Init(rend)) c.enabled = false;
        }
    }

    float FloorUnder(PlayerHealth hp)
    {
        if (Physics.Raycast(hp.Feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            floorY = hit.point.y;
            floorKnown = true;
        }
        else if (!floorKnown)
        {
            floorY = hp.Feet.y;
            floorKnown = true;
        }
        return floorY;
    }

    void ApplyLook()
    {
        if (rend == null) return;

        if (galaxyBody && galaxyMaterial == null)
        {
            var sh = galaxyShader != null ? galaxyShader : Shader.Find("House/GhostGalaxy");
            if (sh != null) galaxyMaterial = new Material(sh) { name = "Ghost Galaxy" };
            else Debug.LogWarning("GhostEnemy: shader House/GhostGalaxy not found, the body keeps its blue colour. Run Tools > House > Set Up Scene.");
        }
        if (voidEyes && voidMaterial == null)
        {
            var sh = voidShader != null ? voidShader : Shader.Find("House/RedVoid");
            if (sh != null) voidMaterial = new Material(sh) { name = "Ghost Void Eyes" };
            else Debug.LogWarning("GhostEnemy: shader House/RedVoid not found, the eyes keep their colour. Run Tools > House > Set Up Scene.");
        }

        var mats = rend.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            string n = mats[i].name.ToLower();
            if (voidEyes && voidMaterial != null && n.Contains("eye")) { mats[i] = voidMaterial; changed = true; }
            else if (galaxyBody && galaxyMaterial != null && n.StartsWith("ghost")) { mats[i] = galaxyMaterial; changed = true; }
        }
        if (!changed) return;
        rend.sharedMaterials = mats;

        var block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetFloat("_Seed", Random.value * 20f);
        rend.SetPropertyBlock(block);
    }

    void UpdateNearSound(float distance)
    {
        var audio = HouseAudio.Instance;
        float target = 0f;
        if (audio != null && audio.ghostNearClip != null && distance < nearDistance)
        {
            float k = 1f - Mathf.InverseLerp(nearFullVolumeDistance, Mathf.Max(nearFullVolumeDistance + 0.1f, nearDistance), distance);
            target = nearVolume * audio.sfxVolume * k;
        }
        if (target <= 0.001f && (nearSource == null || !nearSource.isPlaying)) return;

        if (nearSource == null)
        {
            nearSource = gameObject.AddComponent<AudioSource>();
            nearSource.clip = audio.ghostNearClip;
            nearSource.loop = true;
            nearSource.playOnAwake = false;
            nearSource.spatialBlend = 0.5f;
            nearSource.rolloffMode = AudioRolloffMode.Linear;
            nearSource.minDistance = 4f;
            nearSource.maxDistance = Mathf.Max(nearDistance + 4f, 12f);
            nearSource.volume = 0f;
        }
        nearSource.volume = Mathf.MoveTowards(nearSource.volume, target, 2.5f * Time.deltaTime);
        if (target > 0.001f && !nearSource.isPlaying)
        {
            nearSource.time = Random.value * Mathf.Max(0.01f, nearSource.clip.length - 0.05f);
            nearSource.Play();
        }
        else if (target <= 0.001f && nearSource.volume <= 0.001f) nearSource.Stop();
    }

    protected override void Update()
    {
        if (dead)
        {

            if (nearSource != null && nearSource.isPlaying)
            {
                nearSource.volume = Mathf.MoveTowards(nearSource.volume, 0f, 4f * Time.deltaTime);
                if (nearSource.volume <= 0.001f) nearSource.Stop();
            }
            return;
        }
        var hp = PlayerHealth.Instance;
        if (hp != null && !hp.IsDead)
        {
            Vector3 centre = Center;
            Vector3 toPlayer = hp.TargetPoint - centre;
            Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);

            Vector3 move = (flat.magnitude > stopDistance && !IsKnockedBack) ? flat.normalized * speed * Time.deltaTime : Vector3.zero;

            float floor = FloorUnder(hp);
            float near = 1f - Mathf.InverseLerp(arrivedRadius, Mathf.Max(arrivedRadius + 0.1f, approachRadius), flat.magnitude);
            float altitude = Mathf.Lerp(spawnAltitude, hoverHeight, near * near * (3f - 2f * near));
            float wantY = floor + altitude + Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmount;
            float newY = Mathf.MoveTowards(centre.y, wantY, verticalSpeed * Time.deltaTime);

            transform.position += new Vector3(move.x, newY - centre.y, move.z);

            UpdateNearSound(Vector3.Distance(Center, hp.TargetPoint));
            FaceTowards(flat);
        }
        if ((hp == null || hp.IsDead) && nearSource != null && nearSource.isPlaying) nearSource.Stop();

        if (!dead && Time.time >= nextStab)
        {
            nextStab = Time.time + Random.Range(stabMinInterval, stabMaxInterval);
            if (Random.value <= stabChance) HouseAudio.PlayGhostStab(Center);
        }
        base.Update();
    }
}
