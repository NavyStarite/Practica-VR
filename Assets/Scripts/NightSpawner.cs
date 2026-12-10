using System.Collections.Generic;
using UnityEngine;

public class NightSpawner : MonoBehaviour
{
    public GameObject ghostPrefab;
    public GameObject monsterPrefab;
    public GameObject bagPrefab;
    public GameObject mrpPrefab;
    public GameObject tankPrefab;
    public Transform jungleJim;
    public Transform navRoot;

    public const int HardMaxGhosts = 10;
    public const int HardMaxMonsters = 15;
    public const int HardMaxMrP = 2;
    public const int HardMaxTanks = 10;
    public const int HardMaxBags = 5;

    public const int TuningVersion = 4;
    [HideInInspector] public int tuningVersion;

    [Header("How many at the same time (hard limit: 10 ghosts, 15 electric balls)")]
    [Range(0, HardMaxGhosts)] public int maxGhosts = HardMaxGhosts;
    [Range(0, HardMaxMonsters)] public int maxMonsters = HardMaxMonsters;

    [Header("How often (seconds between spawns, picked at random each time)")]
    public float monsterMinInterval = 5f;
    public float monsterMaxInterval = 12f;
    public float ghostMinInterval = 15f;
    public float ghostMaxInterval = 35f;
    [Header("MrP (hard limit: 2 at the same time)")]
    [Range(0, HardMaxMrP)] public int maxMrP = 2;
    public float mrpMinInterval = 25f;
    public float mrpMaxInterval = 45f;
    public float mrpMinDistance = 12f;
    public float mrpMaxDistance = 30f;

    [Header("Living Tank (hard limit: 10 at the same time)")]
    [Range(0, HardMaxTanks)] public int maxTanks = HardMaxTanks;
    public float tankMinInterval = 10f;
    public float tankMaxInterval = 20f;
    public float tankMinDistance = 22f;
    public float tankMaxDistance = 60f;
    [Range(0f, 1f)] public float jimSpawnChance = 0.4f;

    [Header("Health bags (day AND night; hard limit: 5 at the same time)")]
    [Range(0, HardMaxBags)] public int maxBags = HardMaxBags;
    public float bagMinInterval = 20f;
    public float bagMaxInterval = 40f;
    public float bagMinDistance = 5f;
    public float bagMaxDistance = 25f;
    public float bagDropHeight = 14f;
    [Range(0f, 1f)] public float bagJimChance = 0.35f;
    public float bagJimMaxDistance = 40f;

    [Header("Where (set by Set Up Scene from the model)")]
    public Bounds roofArea;
    public Bounds fenceArea;
    public float dropHeight = 14f;
    public float fenceMargin = 2f;
    public float ghostMinHeight = 0.8f;
    public float ghostMaxHeight = 5f;

    [Header("Fallback if the areas above are empty (distance from the player, metres)")]
    public float minDistance = 6f;
    public float maxDistance = 16f;

    DayNightSwitch dayNight;
    readonly List<GameObject> ghosts = new List<GameObject>();
    readonly List<GameObject> monsters = new List<GameObject>();
    readonly List<GameObject> mrps = new List<GameObject>();
    readonly List<GameObject> tanks = new List<GameObject>();
    readonly List<GameObject> bags = new List<GameObject>();
    float nextGhost, nextMonster, nextMrP, nextTank, nextBag;
    bool wasNight;

    public void ApplyDefaultSpawnTuning()
    {
        maxGhosts = HardMaxGhosts;
        maxMonsters = HardMaxMonsters;
        monsterMinInterval = 5f;  monsterMaxInterval = 12f;
        ghostMinInterval = 15f;   ghostMaxInterval = 35f;
        maxMrP = 2;               mrpMinInterval = 25f;  mrpMaxInterval = 45f;
        tuningVersion = TuningVersion;
    }

    void Start()
    {
        if (tuningVersion < TuningVersion) ApplyDefaultSpawnTuning();
        dayNight = FindFirstObjectByType<DayNightSwitch>();
        ghostPrefab = HousePrefabs.Get("Ghost", ghostPrefab);
        monsterPrefab = HousePrefabs.Get("Monster", monsterPrefab);
        mrpPrefab = HousePrefabs.Get("MrP", mrpPrefab);
        bagPrefab = HousePrefabs.Get("Bag", bagPrefab);
        tankPrefab = HousePrefabs.Get("LivingTank", tankPrefab);
        if (jungleJim == null)
        {
            var found = GameObject.Find("JungleJim");
            if (found == null) found = GameObject.Find("Bridges.001");
            if (found != null) jungleJim = found.transform;
        }
        nextBag = Time.time + Random.Range(bagMinInterval * 0.5f, bagMinInterval);
        if (mrpPrefab != null)
        {

            var mrp = mrpPrefab.GetComponent<MrPEnemy>();
            float radius = (mrp != null ? mrp.BodyRadiusWorld : 0.7f) + 0.05f;
            float height = mrp != null ? Mathf.Min(mrp.targetHeight * mrp.sizeMultiplier, mrp.maxBodyHeight) : 1.4f;
            MrPNavMesh.Ensure(navRoot, radius, height);
        }
        else if (tankPrefab != null)
        {

            var tank = tankPrefab.GetComponent<TankEnemy>();
            float radius = (tank != null ? tank.BodyRadiusWorld : 0.6f) + 0.05f;
            float height = tank != null ? Mathf.Min(tank.targetHeight, tank.maxBodyHeight) : 2f;
            MrPNavMesh.Ensure(navRoot, radius, height);
        }
        if (ghostPrefab == null || monsterPrefab == null)
            Debug.LogWarning("NightSpawner: the Ghost / Monster prefab is missing. Run Tools > House > Set Up Scene.");
        if (dayNight == null) Debug.LogWarning("NightSpawner: no DayNightSwitch found, so it never becomes night.");
    }

    bool IsNight => dayNight != null && !dayNight.IsDay;

    int GhostLimit => Mathf.Clamp(maxGhosts, 0, HardMaxGhosts);
    int MonsterLimit => Mathf.Clamp(maxMonsters, 0, HardMaxMonsters);
    int MrPLimit => Mathf.Clamp(maxMrP, 0, HardMaxMrP);
    float TankMinDistance => Mathf.Max(tankMinDistance, 22f);
    int TankLimit => Mathf.Clamp(maxTanks, 0, HardMaxTanks);
    int BagLimit => Mathf.Clamp(maxBags, 0, HardMaxBags);

    void Update()
    {
        ghosts.RemoveAll(g => g == null);
        monsters.RemoveAll(g => g == null);
        mrps.RemoveAll(g => g == null);
        tanks.RemoveAll(g => g == null);
        bags.RemoveAll(g => g == null);

        var bagHp = PlayerHealth.Instance;
        if (bagHp != null && !bagHp.IsDead && Time.time >= nextBag)
        {
            nextBag = Time.time + Random.Range(bagMinInterval, Mathf.Max(bagMinInterval, bagMaxInterval));
            TrySpawnBag(bagHp);
        }

        bool night = IsNight;
        if (!night)
        {
            if (wasNight) ClearAll();
            wasNight = false;
            return;
        }
        if (!wasNight)
        {
            wasNight = true;
            nextGhost = Time.time + Random.Range(ghostMinInterval * 0.5f, ghostMinInterval);
            nextMonster = Time.time + Random.Range(2f, monsterMinInterval);
            nextMrP = Time.time + Random.Range(mrpMinInterval * 0.5f, mrpMinInterval);
            nextTank = Time.time + Random.Range(3f, Mathf.Max(3.5f, tankMinInterval));
        }

        var hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;

        if (Time.time >= nextMonster)
        {
            nextMonster = Time.time + Random.Range(monsterMinInterval, monsterMaxInterval);
            TrySpawnMonster(hp);
        }
        if (Time.time >= nextGhost)
        {
            nextGhost = Time.time + Random.Range(ghostMinInterval, ghostMaxInterval);
            TrySpawnGhost(hp);
        }
        if (Time.time >= nextMrP)
        {
            nextMrP = Time.time + Random.Range(mrpMinInterval, mrpMaxInterval);
            TrySpawnMrP(hp);
        }
        if (Time.time >= nextTank)
        {
            nextTank = Time.time + Random.Range(tankMinInterval, Mathf.Max(tankMinInterval, tankMaxInterval));
            TrySpawnTank(hp);
        }
    }

    Vector3 RandomRing(Vector3 around)
    {
        Vector2 c = Random.insideUnitCircle.normalized * Random.Range(minDistance, maxDistance);
        return around + new Vector3(c.x, 0f, c.y);
    }

    static GameObject Clone(GameObject template)
    {
        var copy = Instantiate(template);
        copy.transform.SetParent(null, true);
        return copy;
    }

    void TrySpawnGhost(PlayerHealth hp)
    {
        if (ghostPrefab == null || ghosts.Count >= GhostLimit) return;
        Vector3 p;
        if (fenceArea.size.sqrMagnitude > 0.01f)
        {

            float ex = fenceArea.extents.x + fenceMargin, ez = fenceArea.extents.z + fenceMargin;
            float along = Random.value * 2f - 1f;
            int side = Random.Range(0, 4);
            Vector3 c = fenceArea.center;
            if (side == 0) p = new Vector3(c.x + ex, 0f, c.z + along * ez);
            else if (side == 1) p = new Vector3(c.x - ex, 0f, c.z + along * ez);
            else if (side == 2) p = new Vector3(c.x + along * ex, 0f, c.z + ez);
            else p = new Vector3(c.x + along * ex, 0f, c.z - ez);
            p.y = fenceArea.min.y + Random.Range(ghostMinHeight, ghostMaxHeight);
        }
        else
        {
            p = RandomRing(hp.transform.position);
            p.y = hp.Feet.y + Random.Range(ghostMinHeight, ghostMaxHeight);
        }

        var g = Clone(ghostPrefab);
        g.transform.position = p;
        g.SetActive(true);
        ghosts.Add(g);
    }

    void TrySpawnMonster(PlayerHealth hp)
    {
        if (monsterPrefab == null || monsters.Count >= MonsterLimit) return;

        if (roofArea.size.sqrMagnitude > 0.01f)
        {

            Vector3 c = roofArea.center;
            float x = c.x + (Random.value * 2f - 1f) * roofArea.extents.x * 0.8f;
            float z = c.z + (Random.value * 2f - 1f) * roofArea.extents.z * 0.8f;
            var fall = Clone(monsterPrefab);
            fall.transform.position = new Vector3(x, roofArea.max.y + dropHeight, z);
            fall.SetActive(true);
            monsters.Add(fall);
            return;
        }

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector3 p = RandomRing(hp.transform.position);
            if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            Vector3 spawn = ground.point + Vector3.up * 0.6f;
            if (Physics.CheckSphere(spawn, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            var m = Clone(monsterPrefab);
            m.transform.position = spawn;
            m.SetActive(true);
            monsters.Add(m);
            return;
        }
    }

    void TrySpawnMrP(PlayerHealth hp)
    {
        if (mrpPrefab == null || mrps.Count >= MrPLimit) return;

        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(mrpMinDistance, Mathf.Max(mrpMinDistance + 1f, mrpMaxDistance));
            Vector3 p = hp.Feet + new Vector3(c.x, 0f, c.y);

            if (fenceArea.size.sqrMagnitude > 0.01f && (p.x < fenceArea.min.x || p.x > fenceArea.max.x || p.z < fenceArea.min.z || p.z > fenceArea.max.z))
                continue;

            if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 5f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (ground.normal.y < 0.7f) continue;
            Vector3 spawn = ground.point + Vector3.up * 0.05f;

            if (Physics.CheckCapsule(spawn + Vector3.up * 0.5f, spawn + Vector3.up * 1.2f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;

            bool indoors = Physics.Raycast(spawn + Vector3.up * 0.3f, Vector3.up, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            if (indoors && attempt < 14) continue;

            var m = Clone(mrpPrefab);
            m.transform.position = spawn;
            m.SetActive(true);
            mrps.Add(m);
            return;
        }
    }

    void TrySpawnTank(PlayerHealth hp)
    {
        if (tankPrefab == null || tanks.Count >= TankLimit) return;

        bool preferJim = jungleJim != null && Random.value < jimSpawnChance;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            bool onJim = preferJim && attempt < 25;
            if (!FindTankSpot(hp, onJim, out Vector3 spawn)) continue;

            var t = Clone(tankPrefab);
            t.transform.position = spawn;
            t.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            t.SetActive(true);
            tanks.Add(t);
            return;
        }
    }

    bool JimBounds(out Bounds b)
    {
        b = new Bounds();
        if (jungleJim == null) return false;
        var col = jungleJim.GetComponentInChildren<Collider>();
        if (col != null) { b = col.bounds; return true; }
        var r = jungleJim.GetComponentInChildren<Renderer>();
        if (r != null) { b = r.bounds; return true; }
        return false;
    }

    bool FindTankSpot(PlayerHealth hp, bool onJim, out Vector3 spawn)
    {
        spawn = Vector3.zero;
        Vector3 p;
        if (onJim)
        {
            if (!JimBounds(out Bounds jb)) return false;
            p = new Vector3(Random.Range(jb.min.x, jb.max.x), 0f, Random.Range(jb.min.z, jb.max.z));
        }
        else if (fenceArea.size.sqrMagnitude > 0.01f)
        {
            const float margin = 1.5f;
            p = new Vector3(Random.Range(fenceArea.min.x + margin, fenceArea.max.x - margin), 0f, Random.Range(fenceArea.min.z + margin, fenceArea.max.z - margin));
        }
        else
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(TankMinDistance, Mathf.Max(TankMinDistance + 1f, tankMaxDistance));
            p = hp.Feet + new Vector3(c.x, 0f, c.y);
        }

        float dx = p.x - hp.Feet.x, dz = p.z - hp.Feet.z;
        float flat = Mathf.Sqrt(dx * dx + dz * dz);
        if (flat < TankMinDistance || flat > Mathf.Max(TankMinDistance + 1f, tankMaxDistance)) return false;

        float top = Mathf.Max(hp.Feet.y, roofArea.max.y) + 40f;
        var hits = Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, top + 60f, ~0, QueryTriggerInteraction.Ignore);
        var spots = new List<Vector3>();
        foreach (var h in hits)
        {
            var col = h.collider;
            if (col == null || h.normal.y < 0.8f) continue;

            bool isJim = jungleJim != null && col.transform.IsChildOf(jungleJim);
            bool isGrass = col.name.ToLowerInvariant().Contains("grass");
            if (onJim ? !isJim : !isGrass) continue;

            Vector3 s = h.point + Vector3.up * 0.05f;

            if (Physics.CheckCapsule(s + Vector3.up * 0.9f, s + Vector3.up * 1.7f, 0.55f, ~0, QueryTriggerInteraction.Ignore)) continue;

            if (!onJim && Physics.Raycast(s + Vector3.up * 0.5f, Vector3.up, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
            spots.Add(s);
        }
        if (spots.Count == 0) return false;
        spawn = spots[Random.Range(0, spots.Count)];
        return true;
    }

    void TrySpawnBag(PlayerHealth hp)
    {
        if (bagPrefab == null || bags.Count >= BagLimit) return;

        bool preferJim = jungleJim != null && Random.value < bagJimChance;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            bool onJim = preferJim && attempt < 25;
            if (!FindBagSpot(hp, onJim, out Vector3 spot, out float dropFrom)) continue;

            var bag = Clone(bagPrefab);
            bag.transform.position = new Vector3(spot.x, spot.y + dropFrom, spot.z);
            bag.SetActive(true);
            bags.Add(bag);
            return;
        }
    }

    bool FindBagSpot(PlayerHealth hp, bool onJim, out Vector3 spot, out float dropFrom)
    {
        spot = Vector3.zero;
        dropFrom = bagDropHeight;
        Vector3 p;
        float minD = bagMinDistance, maxD = Mathf.Max(bagMinDistance + 1f, bagMaxDistance);
        if (onJim)
        {
            if (!JimBounds(out Bounds jb)) return false;
            p = new Vector3(Random.Range(jb.min.x, jb.max.x), 0f, Random.Range(jb.min.z, jb.max.z));
            maxD = Mathf.Max(maxD, bagJimMaxDistance);
        }
        else
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(minD, maxD);
            p = hp.Feet + new Vector3(c.x, 0f, c.y);
            if (fenceArea.size.sqrMagnitude > 0.01f)
            {
                const float margin = 1.5f;
                if (p.x < fenceArea.min.x + margin || p.x > fenceArea.max.x - margin || p.z < fenceArea.min.z + margin || p.z > fenceArea.max.z - margin)
                    return false;
            }
        }

        float dx = p.x - hp.Feet.x, dz = p.z - hp.Feet.z;
        float flat = Mathf.Sqrt(dx * dx + dz * dz);
        if (flat < minD || flat > maxD) return false;

        float top = Mathf.Max(hp.Feet.y, roofArea.max.y) + 40f;
        var hits = Physics.RaycastAll(new Vector3(p.x, top, p.z), Vector3.down, top + 60f, ~0, QueryTriggerInteraction.Ignore);
        var spots = new List<Vector3>();
        var drops = new List<float>();
        foreach (var h in hits)
        {
            var col = h.collider;
            if (col == null || h.normal.y < 0.8f) continue;

            bool isJim = jungleJim != null && col.transform.IsChildOf(jungleJim);
            bool isGrass = col.name.ToLowerInvariant().Contains("grass");
            if (onJim ? !isJim : !isGrass) continue;

            Vector3 s = h.point + Vector3.up * 0.05f;

            if (Physics.CheckSphere(s + Vector3.up * 0.5f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;

            float clear = bagDropHeight;
            if (Physics.Raycast(s + Vector3.up * 0.5f, Vector3.up, out RaycastHit roof, bagDropHeight + 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!onJim) continue;
                clear = roof.distance - 0.4f;
            }
            if (clear < 0.8f) continue;

            spots.Add(s);
            drops.Add(Mathf.Min(bagDropHeight, clear));
        }
        if (spots.Count == 0) return false;
        int i = Random.Range(0, spots.Count);
        spot = spots[i];
        dropFrom = drops[i];
        return true;
    }

    void ClearAll()
    {
        foreach (var g in ghosts) BurnAway(g);
        foreach (var m in monsters) BurnAway(m);
        foreach (var m in mrps) BurnAway(m);
        foreach (var t in tanks) BurnAway(t);
        ghosts.Clear();
        monsters.Clear();
        mrps.Clear();
        tanks.Clear();
    }

    static void BurnAway(GameObject go)
    {
        if (go == null) return;
        var enemy = go.GetComponent<EnemyBase>();
        if (enemy != null) enemy.BurnAway(Random.Range(0f, 1.5f));
        else Destroy(go);
    }
}
