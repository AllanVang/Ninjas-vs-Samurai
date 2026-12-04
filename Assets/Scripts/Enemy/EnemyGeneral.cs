using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class EnemyGeneral : MonoBehaviour
{
    public enum WaveMode
    {
        CustomList,
        Automatic
    }

    public enum RampStyle
    {
        Even,
        Escalating,
        FrontLoaded
    }

    [System.Serializable]
    public class EnemyType
    {
        public string label = "Grunt";
        public GameObject prefab;

        [Tooltip("Higher = chosen more often when a wave is put together.")]
        [Min(0f)] public float weight = 1f;
    }

    private struct Fighter
    {
        public Vector3Int cell;
        public float power;
        public float dps;
        public float health;
        public float speed;
    }

    private class ScoredPlan
    {
        public int[] counts;
        public float score;
    }

    [Header("References (found automatically if left empty)")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    [Header("Army")]
    [Tooltip("How many enemies the general has for the whole game.")]
    [SerializeField, Min(1)] private int totalEnemies = 20;
    [SerializeField] private List<EnemyType> enemyTypes = new List<EnemyType>();

    [Tooltip("Optional. Spawned enemies are placed under this object in the Hierarchy.")]
    [SerializeField] private Transform unitParent;

    [Header("Waves")]
    [SerializeField] private WaveMode waveMode = WaveMode.CustomList;

    [Tooltip("Enemies sent in each wave, in order. If the list adds up to more than Total Enemies, the extras are cut. If it adds up to less, the last size repeats until the army is used up.")]
    [SerializeField] private List<int> customWaveSizes = new List<int> { 2, 3, 4, 5, 6 };

    [Tooltip("Automatic mode only: how many waves to split the army into.")]
    [SerializeField, Min(1)] private int automaticWaveCount = 5;

    [Tooltip("Automatic mode only: how the army is spread across the waves.")]
    [SerializeField] private RampStyle automaticRamp = RampStyle.Escalating;

    [Tooltip("Seconds before the first wave, so you can set up.")]
    [SerializeField, Min(0f)] private float openingDelay = 10f;

    [Tooltip("Seconds from the start of one wave to the start of the next.")]
    [SerializeField, Min(1f)] private float waveInterval = 15f;

    [Header("Spawn Formation")]
    [Tooltip("An empty object at the top center of the map, on a walkable tile. If empty, the top center of the camera view is used.")]
    [SerializeField] private Transform spawnGate;

    [SerializeField, Min(1)] private int maxPerRow = 4;
    [SerializeField, Min(1)] private int columnSpacing = 1;

    [Tooltip("Seconds between one row spawning and the row behind it.")]
    [SerializeField, Min(0f)] private float rowDelay = 1.2f;

    [SerializeField, Min(0)] private int spawnSearchRadius = 3;

    [Header("General AI")]
    [Tooltip("0 = picks a plan at random. 1 = always evaluates the battlefield.")]
    [Range(0f, 1f)] [SerializeField] private float intelligence = 0.9f;

    [Tooltip("Higher = values damaging buildings over keeping its troops alive.")]
    [Range(0f, 2f)] [SerializeField] private float aggression = 1f;

    [Tooltip("Chance of picking the second best plan instead of the best.")]
    [Range(0f, 1f)] [SerializeField] private float unpredictability = 0.1f;

    [Tooltip("The general imagines your best reply to each plan and keeps the plan that holds up.")]
    [SerializeField] private bool considerPlayerReaction = true;

    [Tooltip("How long the general expects an assault to last when estimating damage.")]
    [SerializeField, Min(1f)] private float assaultSeconds = 20f;

    [Tooltip("How many seconds late a defender can arrive and still help a little.")]
    [SerializeField, Min(0.1f)] private float reactionWindowSeconds = 10f;

    [Tooltip("When a wave is split between two buildings, the share sent to the main target.")]
    [Range(0.5f, 0.9f)] [SerializeField] private float splitRatio = 0.7f;

    public int WaveNumber { get; private set; }
    public int TotalWaves { get; private set; }
    public int EnemiesSpawned { get; private set; }
    public int TotalEnemies => totalEnemies;
    public bool AllWavesSent { get; private set; }

    public int EnemiesAlive
    {
        get
        {
            aliveEnemies.RemoveAll(unit => unit == null || unit.IsDead);
            return aliveEnemies.Count;
        }
    }

    public bool IsFinished => AllWavesSent && EnemiesAlive == 0;

    private readonly List<UnitCombatStats> aliveEnemies = new List<UnitCombatStats>();
    private List<int> waveSizes = new List<int>();

    private void Start()
    {
        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        if (occupancyManager == null)
            occupancyManager = FindAnyObjectByType<UnitOccupancyManager>();

        if (gridManager == null || occupancyManager == null)
        {
            Debug.LogError("EnemyGeneral: GridManager or UnitOccupancyManager not found!");
            return;
        }

        if (!HasValidEnemyType())
        {
            Debug.LogError("EnemyGeneral: add an enemy prefab to the Enemy Types list!");
            return;
        }

        waveSizes = BuildWaveSizes();
        TotalWaves = waveSizes.Count;

        StartCoroutine(WaveLoop());
    }

    private IEnumerator WaveLoop()
    {
        yield return new WaitForSeconds(openingDelay);

        for (int i = 0; i < waveSizes.Count; i++)
        {
            if (!BaseBuilding.AnyAlive())
                break;

            WaveNumber = i + 1;
            float waveStart = Time.time;

            yield return StartCoroutine(SpawnWave(waveSizes[i]));

            if (i < waveSizes.Count - 1)
            {
                float wait = waveInterval - (Time.time - waveStart);

                if (wait > 0f)
                    yield return new WaitForSeconds(wait);
            }
        }

        AllWavesSent = true;
    }

    private bool HasValidEnemyType()
    {
        foreach (EnemyType type in enemyTypes)
        {
            if (type != null && type.prefab != null)
                return true;
        }

        return false;
    }

    private List<int> BuildWaveSizes()
    {
        List<int> sizes = new List<int>();
        int remaining = totalEnemies;

        if (waveMode == WaveMode.CustomList)
        {
            int last = 1;

            foreach (int entry in customWaveSizes)
            {
                if (remaining <= 0)
                    break;

                int size = Mathf.Clamp(entry, 1, remaining);
                sizes.Add(size);
                remaining -= size;
                last = size;
            }

            while (remaining > 0)
            {
                int size = Mathf.Min(last, remaining);
                sizes.Add(size);
                remaining -= size;
            }

            return sizes;
        }

        int count = Mathf.Max(1, Mathf.Min(automaticWaveCount, totalEnemies));
        float[] weights = new float[count];

        for (int i = 0; i < count; i++)
        {
            switch (automaticRamp)
            {
                case RampStyle.Escalating:
                    weights[i] = i + 1;
                    break;

                case RampStyle.FrontLoaded:
                    weights[i] = count - i;
                    break;

                default:
                    weights[i] = 1f;
                    break;
            }
        }

        return Distribute(totalEnemies, weights);
    }

    private static List<int> Distribute(int total, float[] weights)
    {
        float sum = 0f;

        foreach (float weight in weights)
            sum += weight;

        int[] amounts = new int[weights.Length];
        float[] fractions = new float[weights.Length];
        int assigned = 0;

        for (int i = 0; i < weights.Length; i++)
        {
            float exact = total * weights[i] / sum;
            amounts[i] = Mathf.FloorToInt(exact);
            fractions[i] = exact - amounts[i];
            assigned += amounts[i];
        }

        int leftover = total - assigned;

        while (leftover > 0)
        {
            int best = 0;

            for (int i = 1; i < weights.Length; i++)
            {
                if (fractions[i] > fractions[best])
                    best = i;
            }

            amounts[best]++;
            fractions[best] = -1f;
            leftover--;
        }

        List<int> result = new List<int>();

        foreach (int amount in amounts)
        {
            if (amount > 0)
                result.Add(amount);
        }

        return result;
    }

    private IEnumerator SpawnWave(int size)
    {
        List<BaseBuilding> buildings = GetObjectives();

        if (buildings.Count == 0)
            yield break;

        List<EnemyType> roster = RollRoster(size);
        Vector3Int gateCell = GetGateCell();

        int[] counts = ChoosePlan(roster, buildings, gateCell);
        List<BaseBuilding> targets = ExpandTargets(counts, buildings);

        HashSet<Vector3Int> claimed = new HashSet<Vector3Int>();
        int index = 0;

        while (index < size)
        {
            int rowCount = Mathf.Min(maxPerRow, size - index);
            int firstColumn = -(rowCount / 2);

            claimed.Clear();

            for (int i = 0; i < rowCount; i++)
            {
                Vector3Int wanted = gateCell +
                    new Vector3Int((firstColumn + i) * columnSpacing, 0, 0);

                SpawnUnit(roster[index + i], targets[index + i], wanted, claimed);
            }

            index += rowCount;

            if (index < size)
                yield return new WaitForSeconds(rowDelay);
        }
    }

    private List<BaseBuilding> GetObjectives()
    {
        List<BaseBuilding> list = new List<BaseBuilding>();

        foreach (BaseBuilding candidate in BaseBuilding.All)
        {
            if (candidate != null && !candidate.IsDead && candidate.IsObjective)
                list.Add(candidate);
        }

        return list;
    }

    private List<EnemyType> RollRoster(int size)
    {
        List<EnemyType> roster = new List<EnemyType>();
        float total = 0f;

        foreach (EnemyType type in enemyTypes)
        {
            if (type != null && type.prefab != null)
                total += type.weight;
        }

        for (int n = 0; n < size; n++)
        {
            float roll = Random.Range(0f, total);
            EnemyType chosen = null;

            foreach (EnemyType type in enemyTypes)
            {
                if (type == null || type.prefab == null)
                    continue;

                chosen = type;
                roll -= type.weight;

                if (roll <= 0f)
                    break;
            }

            roster.Add(chosen);
        }

        return roster;
    }

    private int[] ChoosePlan(List<EnemyType> roster, List<BaseBuilding> buildings, Vector3Int gateCell)
    {
        List<int[]> plans = GeneratePlans(roster.Count, buildings.Count);
        int[] chosen;
        string reason;

        if (plans.Count == 1)
        {
            chosen = plans[0];
            reason = "only option";
        }
        else if (Random.value > intelligence)
        {
            chosen = plans[Random.Range(0, plans.Count)];
            reason = "random";
        }
        else
        {
            Fighter[] attackers = BuildAttackers(roster, out float attackerSpeed);
            float[][] defense = BuildDefense(buildings, FindDefenders(), attackerSpeed, gateCell);

            List<ScoredPlan> scored = new List<ScoredPlan>();

            foreach (int[] plan in plans)
            {
                float worst = float.MaxValue;

                for (int r = 0; r < defense.Length; r++)
                    worst = Mathf.Min(worst, ScorePlan(plan, attackers, buildings, defense[r]));

                scored.Add(new ScoredPlan { counts = plan, score = worst });
            }

            scored.Sort((x, y) => y.score.CompareTo(x.score));

            int pick = 0;
            reason = "best";

            if (scored.Count > 1 && Random.value < unpredictability)
            {
                pick = 1;
                reason = "second best";
            }

            chosen = scored[pick].counts;
            reason += " (score " + scored[pick].score.ToString("0.00") + ")";
        }

        string text = "Wave " + WaveNumber + ": " + roster.Count + " enemies.";

        foreach (int b in GroupOrder(chosen))
            text += " " + buildings[b].name + " x" + chosen[b] + ";";

        Debug.Log(text + " Plan: " + reason);

        return chosen;
    }

    private List<int[]> GeneratePlans(int n, int m)
    {
        List<int[]> plans = new List<int[]>();
        HashSet<string> seen = new HashSet<string>();

        for (int b = 0; b < m; b++)
        {
            int[] counts = new int[m];
            counts[b] = n;
            AddPlan(plans, seen, counts);
        }

        int major = Mathf.Max(1, Mathf.RoundToInt(n * splitRatio));
        int minor = n - major;

        if (minor >= 1)
        {
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    if (i == j)
                        continue;

                    int[] counts = new int[m];
                    counts[i] = major;
                    counts[j] = minor;
                    AddPlan(plans, seen, counts);
                }
            }
        }

        if (m >= 2)
        {
            int[] even = new int[m];

            for (int b = 0; b < m; b++)
                even[b] = n / m + (b < n % m ? 1 : 0);

            AddPlan(plans, seen, even);
        }

        return plans;
    }

    private static void AddPlan(List<int[]> plans, HashSet<string> seen, int[] counts)
    {
        string key = string.Join(",", counts);

        if (seen.Add(key))
            plans.Add(counts);
    }

    private static List<int> GroupOrder(int[] counts)
    {
        List<int> order = new List<int>();

        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] > 0)
                order.Add(i);
        }

        order.Sort((x, y) => counts[y] != counts[x]
            ? counts[y].CompareTo(counts[x])
            : x.CompareTo(y));

        return order;
    }

    private List<BaseBuilding> ExpandTargets(int[] counts, List<BaseBuilding> buildings)
    {
        List<BaseBuilding> targets = new List<BaseBuilding>();

        foreach (int b in GroupOrder(counts))
        {
            for (int i = 0; i < counts[b]; i++)
                targets.Add(buildings[b]);
        }

        return targets;
    }

    private Fighter[] BuildAttackers(List<EnemyType> roster, out float averageSpeed)
    {
        Fighter[] result = new Fighter[roster.Count];
        float speedTotal = 0f;

        for (int i = 0; i < roster.Count; i++)
        {
            UnitCombatStats stats = roster[i].prefab.GetComponent<UnitCombatStats>();
            UnitMovement movement = roster[i].prefab.GetComponent<UnitMovement>();

            result[i] = MakeFighter(stats, movement, Vector3Int.zero, false);
            speedTotal += result[i].speed;
        }

        averageSpeed = roster.Count > 0 ? speedTotal / roster.Count : 3f;

        return result;
    }

    private List<Fighter> FindDefenders()
    {
        List<Fighter> list = new List<Fighter>();
        UnitFaction[] units = FindObjectsByType<UnitFaction>();

        foreach (UnitFaction unit in units)
        {
            if (unit == null || unit.Team != UnitFaction.Faction.Player)
                continue;

            UnitCombatStats stats = unit.GetComponent<UnitCombatStats>();
            UnitGridController grid = unit.GetComponent<UnitGridController>();

            if (stats == null || grid == null || stats.IsDead)
                continue;

            list.Add(MakeFighter(stats, unit.GetComponent<UnitMovement>(), grid.CurrentCell, true));
        }

        return list;
    }

    private static Fighter MakeFighter(UnitCombatStats stats, UnitMovement movement, Vector3Int cell, bool useCurrentHealth)
    {
        float dps = 5f;
        float health = 50f;

        if (stats != null)
        {
            dps = stats.AttackDamage / Mathf.Max(0.1f, stats.AttackCooldown);
            health = useCurrentHealth ? stats.CurrentHealth : stats.MaxHealth;
        }

        Fighter fighter = new Fighter();
        fighter.cell = cell;
        fighter.dps = dps;
        fighter.health = health;
        fighter.power = Mathf.Sqrt(Mathf.Max(0.01f, dps * health));
        fighter.speed = movement != null ? movement.MoveSpeed : 3f;

        return fighter;
    }

    private float[][] BuildDefense(List<BaseBuilding> buildings, List<Fighter> defenders, float attackerSpeed, Vector3Int gateCell)
    {
        int m = buildings.Count;
        int replyCount = considerPlayerReaction ? m + 1 : 1;

        float[] arrival = new float[m];

        for (int b = 0; b < m; b++)
            arrival[b] = buildings[b].DistanceFrom(gateCell) / Mathf.Max(0.1f, attackerSpeed);

        float[][] reach = new float[defenders.Count][];

        for (int d = 0; d < defenders.Count; d++)
        {
            reach[d] = new float[m];

            for (int b = 0; b < m; b++)
            {
                float travel = buildings[b].DistanceFrom(defenders[d].cell) /
                               Mathf.Max(0.1f, defenders[d].speed);

                reach[d][b] = Mathf.Clamp01(1f - (travel - arrival[b]) / reactionWindowSeconds);
            }
        }

        float[][] defense = new float[replyCount][];

        for (int r = 0; r < replyCount; r++)
        {
            defense[r] = new float[m];

            for (int d = 0; d < defenders.Count; d++)
            {
                float totalReach = 0f;

                for (int b = 0; b < m; b++)
                    totalReach += reach[d][b];

                for (int b = 0; b < m; b++)
                {
                    float share;

                    if (r == 0)
                        share = reach[d][b] / Mathf.Max(1f, totalReach);
                    else
                        share = (b == r - 1) ? reach[d][b] : 0f;

                    defense[r][b] += defenders[d].power * share;
                }
            }
        }

        return defense;
    }

    private float ScorePlan(int[] counts, Fighter[] roster, List<BaseBuilding> buildings, float[] defense)
    {
        int n = roster.Length;
        float value = 0f;
        float loss = 0f;
        int cursor = 0;

        foreach (int b in GroupOrder(counts))
        {
            int groupSize = counts[b];
            float power = 0f;
            float dps = 0f;

            for (int i = 0; i < groupSize; i++)
            {
                power += roster[cursor + i].power;
                dps += roster[cursor + i].dps;
            }

            cursor += groupSize;

            float defensePower = defense[b];
            float surviving = 0f;

            if (power > defensePower && power > 0f)
                surviving = Mathf.Sqrt(power * power - defensePower * defensePower) / power;

            BaseBuilding building = buildings[b];

            float damage = Mathf.Min(building.CurrentHealth, dps * surviving * assaultSeconds);
            float weight = Mathf.Max(0.1f, 1f + (1f - building.HealthPercent) + building.TargetPriority);
            float part = damage / Mathf.Max(1f, building.MaxHealth) * weight;

            if (damage >= building.CurrentHealth - 0.01f)
                part += 0.5f;

            value += part;
            loss += (1f - surviving) * groupSize / n;
        }

        return aggression * value - loss;
    }

    private Vector3Int GetGateCell()
    {
        if (spawnGate != null)
        {
            Vector3Int gate = gridManager.WorldToCell(spawnGate.position);
            return new Vector3Int(gate.x, gate.y, 0);
        }

        Camera cam = Camera.main;

        if (cam == null)
            return Vector3Int.zero;

        Vector3 top = cam.ViewportToWorldPoint(
            new Vector3(0.5f, 1f, Mathf.Abs(cam.transform.position.z)));

        Vector3Int cell = gridManager.WorldToCell(top);

        for (int i = 0; i < 40; i++)
        {
            Vector3Int candidate = new Vector3Int(cell.x, cell.y - i, 0);

            if (gridManager.IsWalkable(candidate))
                return candidate;
        }

        return new Vector3Int(cell.x, cell.y, 0);
    }

    private void SpawnUnit(EnemyType type, BaseBuilding target, Vector3Int wanted, HashSet<Vector3Int> claimed)
    {
        if (!TryFindFreeCell(wanted, claimed, out Vector3Int cell))
        {
            Debug.LogWarning("EnemyGeneral: no free tile near the spawn gate. One enemy was skipped.");
            return;
        }

        claimed.Add(cell);

        GameObject unit = Instantiate(
            type.prefab,
            gridManager.CellToWorld(cell),
            Quaternion.identity,
            unitParent
        );

        EnemiesSpawned++;

        UnitCombatStats stats = unit.GetComponent<UnitCombatStats>();

        if (stats != null)
            aliveEnemies.Add(stats);

        EnemyAI ai = unit.GetComponent<EnemyAI>();

        if (ai != null && target != null)
            ai.SetAssignedBase(target);
    }

    private bool TryFindFreeCell(Vector3Int origin, HashSet<Vector3Int> claimed, out Vector3Int result)
    {
        for (int radius = 0; radius <= spawnSearchRadius; radius++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) != radius)
                        continue;

                    Vector3Int cell = origin + new Vector3Int(dx, dy, 0);

                    if (claimed.Contains(cell))
                        continue;

                    if (!gridManager.IsWalkable(cell))
                        continue;

                    if (occupancyManager.IsOccupied(cell) || occupancyManager.IsReserved(cell))
                        continue;

                    result = cell;
                    return true;
                }
            }
        }

        result = origin;
        return false;
    }

    private void OnDrawGizmos()
    {
        if (spawnGate == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(spawnGate.position, new Vector3(maxPerRow * columnSpacing, 1f, 0.1f));
    }
}