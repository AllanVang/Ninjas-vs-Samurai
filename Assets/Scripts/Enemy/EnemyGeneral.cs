using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class EnemyGeneral : MonoBehaviour
{
    [System.Serializable]
    public class EnemyType
    {
        public string label = "Grunt";
        public GameObject prefab;

        [Tooltip("How much of the wave's budget this unit uses up.")]
        [Min(1)] public int cost = 1;

        [Tooltip("The first wave this unit can appear in.")]
        [Min(1)] public int firstWave = 1;

        [Tooltip("Higher = chosen more often.")]
        [Min(0f)] public float weight = 1f;
    }

    [Header("References (found automatically if left empty)")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    [Header("Setup")]
    [Tooltip("Empty objects placed on walkable tiles at the edge of the map.")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private List<EnemyType> enemyTypes = new List<EnemyType>();

    [Tooltip("Optional. Spawned enemies are placed under this object in the Hierarchy.")]
    [SerializeField] private Transform unitParent;

    [Header("Wave Timing")]
    [SerializeField] private float firstWaveDelay = 20f;
    [SerializeField] private float timeBetweenWaves = 45f;
    [SerializeField] private bool startEarlyWhenCleared = true;
    [SerializeField] private float minTimeBetweenWaves = 10f;
    [SerializeField] private float spawnInterval = 0.6f;
    [SerializeField] private int spawnSearchRadius = 4;

    [Header("Wave Strength")]
    [Tooltip("Budget of wave 1. Each unit costs its 'Cost'.")]
    [SerializeField] private float startingBudget = 4f;
    [SerializeField] private float budgetGrowthPerWave = 2f;
    [SerializeField] private bool adaptToPlayerPerformance = true;
    [SerializeField] private float minDifficulty = 0.6f;
    [SerializeField] private float maxDifficulty = 2.5f;

    [Header("Choosing a Target Building")]
    [Tooltip("Prefer buildings that are already damaged.")]
    [SerializeField] private float weakBaseWeight = 1f;
    [Tooltip("Prefer buildings close to a spawn point.")]
    [SerializeField] private float nearBaseWeight = 1f;
    [Tooltip("Prefer buildings with few player units nearby.")]
    [SerializeField] private float undefendedWeight = 1.5f;
    [Tooltip("Random bonus so the general isn't perfectly predictable.")]
    [SerializeField] private float randomness = 0.3f;
    [Tooltip("How far (in world units) from a building a player unit counts as defending it.")]
    [SerializeField] private float defenseCheckRadius = 6f;

    [Header("Flanking")]
    [SerializeField] private int flankStartWave = 3;
    [Range(0f, 0.5f)]
    [SerializeField] private float flankFraction = 0.3f;

    public int WaveNumber { get; private set; }

    private float difficulty = 1f;
    private readonly List<UnitCombatStats> aliveEnemies = new List<UnitCombatStats>();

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

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("EnemyGeneral: add at least one spawn point!");
            return;
        }

        StartCoroutine(WaveLoop());
    }

    private IEnumerator WaveLoop()
    {
        yield return new WaitForSeconds(firstWaveDelay);

        while (BaseBuilding.AnyAlive())
        {
            WaveNumber++;
            float healthAtStart = BaseBuilding.TotalHealth();

            yield return StartCoroutine(SpawnWave(WaveNumber));

            float timer = 0f;

            while (timer < timeBetweenWaves)
            {
                timer += Time.deltaTime;

                if (startEarlyWhenCleared &&
                    timer >= minTimeBetweenWaves &&
                    WaveCleared())
                    break;

                yield return null;
            }

            if (adaptToPlayerPerformance)
                AdjustDifficulty(healthAtStart);
        }

        Debug.Log("EnemyGeneral: no buildings left to attack.");
    }

    private List<EnemyType> BuildRoster(int wave)
    {
        List<EnemyType> roster = new List<EnemyType>();

        int budget = Mathf.RoundToInt(
            (startingBudget + budgetGrowthPerWave * (wave - 1)) * difficulty);

        while (budget > 0)
        {
            List<EnemyType> options = new List<EnemyType>();
            float totalWeight = 0f;

            foreach (EnemyType type in enemyTypes)
            {
                if (type.prefab == null) continue;
                if (type.firstWave > wave) continue;
                if (Mathf.Max(1, type.cost) > budget) continue;

                options.Add(type);
                totalWeight += type.weight;
            }

            if (options.Count == 0)
                break;

            float roll = Random.Range(0f, totalWeight);
            EnemyType chosen = options[options.Count - 1];

            foreach (EnemyType type in options)
            {
                roll -= type.weight;

                if (roll <= 0f)
                {
                    chosen = type;
                    break;
                }
            }

            roster.Add(chosen);
            budget -= Mathf.Max(1, chosen.cost);
        }

        return roster;
    }

    private List<BaseBuilding> RankBases()
    {
        List<BaseBuilding> bases = new List<BaseBuilding>();

        foreach (BaseBuilding candidate in BaseBuilding.All)
        {
            if (candidate != null && !candidate.IsDead && candidate.IsObjective)
                bases.Add(candidate);
        }

        UnitFaction[] allUnits = FindObjectsByType<UnitFaction>();
        Dictionary<BaseBuilding, float> scores = new Dictionary<BaseBuilding, float>();

        foreach (BaseBuilding candidate in bases)
            scores[candidate] = ScoreBase(candidate, allUnits);

        bases.Sort((x, y) => scores[y].CompareTo(scores[x]));

        return bases;
    }

    private float ScoreBase(BaseBuilding target, UnitFaction[] allUnits)
    {
        float weak = 1f - target.HealthPercent;

        float distance = DistanceFromNearestSpawn(target.transform.position);
        float near = 1f / (1f + distance * 0.1f);

        int defenders = 0;

        foreach (UnitFaction unit in allUnits)
        {
            if (unit == null || unit.Team != UnitFaction.Faction.Player)
                continue;

            if (Vector2.Distance(unit.transform.position, target.transform.position) <= defenseCheckRadius)
                defenders++;
        }

        float undefended = 1f / (1f + defenders);

        return weakBaseWeight * weak +
               nearBaseWeight * near +
               undefendedWeight * undefended +
               Random.Range(0f, randomness) +
               target.TargetPriority;
    }

    private IEnumerator SpawnWave(int wave)
    {
        List<EnemyType> roster = BuildRoster(wave);

        if (roster.Count == 0)
        {
            Debug.LogWarning("EnemyGeneral: no enemy types available. Check the Enemy Types list.");
            yield break;
        }

        List<BaseBuilding> ranked = RankBases();

        if (ranked.Count == 0)
            yield break;

        BaseBuilding primary = ranked[0];
        BaseBuilding secondary = ranked.Count > 1 ? ranked[1] : null;

        int flankCount = 0;

        if (secondary != null && wave >= flankStartWave)
            flankCount = Mathf.FloorToInt(roster.Count * flankFraction);

        Debug.Log("Wave " + wave + ": " + roster.Count + " units (difficulty x" +
                  difficulty.ToString("0.00") + "). Main attack: " + primary.name +
                  (flankCount > 0 ? ", flank (" + flankCount + "): " + secondary.name : ""));

        for (int i = 0; i < roster.Count; i++)
        {
            bool isFlanker = i >= roster.Count - flankCount;
            BaseBuilding target = isFlanker ? secondary : primary;

            yield return StartCoroutine(SpawnUnit(roster[i], target));
            yield return new WaitForSeconds(Mathf.Max(0.1f, spawnInterval));
        }
    }

    private IEnumerator SpawnUnit(EnemyType type, BaseBuilding target)
    {
        Vector3 reference = target != null
            ? target.transform.position
            : spawnPoints[0].position;

        Transform spawnPoint = NearestSpawnTo(reference);
        Vector3Int origin = gridManager.WorldToCell(spawnPoint.position);

        Vector3Int cell;
        int tries = 0;

        while (!TryFindFreeCell(origin, out cell))
        {
            tries++;

            if (tries > 20)
            {
                Debug.LogWarning("EnemyGeneral: no free tile near " + spawnPoint.name);
                yield break;
            }

            yield return new WaitForSeconds(0.5f);
        }

        GameObject unit = Instantiate(
            type.prefab,
            gridManager.CellToWorld(cell),
            Quaternion.identity,
            unitParent
        );

        UnitCombatStats stats = unit.GetComponent<UnitCombatStats>();

        if (stats != null)
            aliveEnemies.Add(stats);

        EnemyAI ai = unit.GetComponent<EnemyAI>();

        if (ai != null && target != null && !target.IsDead)
            ai.SetAssignedBase(target);
    }

    private bool WaveCleared()
    {
        aliveEnemies.RemoveAll(unit => unit == null || unit.IsDead);
        return aliveEnemies.Count == 0;
    }

    private void AdjustDifficulty(float healthAtStart)
    {
        float lost = Mathf.Max(0f, healthAtStart - BaseBuilding.TotalHealth());
        float lostFraction = healthAtStart > 0f ? lost / healthAtStart : 0f;

        if (WaveCleared() && lostFraction < 0.1f)
            difficulty *= 1.15f;
        else if (lostFraction > 0.4f)
            difficulty *= 0.9f;

        difficulty = Mathf.Clamp(difficulty, minDifficulty, maxDifficulty);

        Debug.Log("EnemyGeneral: buildings lost " + Mathf.RoundToInt(lostFraction * 100f) +
                  "% health. Difficulty is now x" + difficulty.ToString("0.00"));
    }

    private float DistanceFromNearestSpawn(Vector3 position)
    {
        float best = float.MaxValue;

        foreach (Transform point in spawnPoints)
        {
            if (point == null) continue;

            best = Mathf.Min(best, Vector2.Distance(point.position, position));
        }

        return best;
    }

    private Transform NearestSpawnTo(Vector3 position)
    {
        Transform best = spawnPoints[0];
        float bestDistance = float.MaxValue;

        foreach (Transform point in spawnPoints)
        {
            if (point == null) continue;

            float d = Vector2.Distance(point.position, position);

            if (d < bestDistance)
            {
                bestDistance = d;
                best = point;
            }
        }

        return best;
    }

    private bool TryFindFreeCell(Vector3Int origin, out Vector3Int result)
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
        if (spawnPoints == null)
            return;

        Gizmos.color = Color.red;

        foreach (Transform point in spawnPoints)
        {
            if (point != null)
                Gizmos.DrawWireSphere(point.position, 0.4f);
        }
    }
}