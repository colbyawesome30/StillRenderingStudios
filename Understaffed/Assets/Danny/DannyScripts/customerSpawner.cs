using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    public Transform spawnPoint;
    [SerializeField] private ParkingManager parkingManager;

    [Header("Drive-thru")]
    public DriveThruLane driveThruLane;
    private readonly Queue<GameObject> driveThruQueue = new Queue<GameObject>();

    [Serializable]
    public struct StoreFronts
    {
        public GameObject storeFrontPoint;
        public GameObject entryPoint;
    }

    public List<StoreFronts> entryList;

    [Serializable]
    public struct CustomerWaveItem
    {
        public GameObject customer;
        public int amountToBeSpawned;
        public int cost;
        [Min(0f)] public float spawnChance;
    }

    [Serializable]
    public class Wave
    {
        public string name;
        public List<CustomerWaveItem> items = new List<CustomerWaveItem>();
    }

    [Header("Waves")]
    public List<Wave> waves = new List<Wave>();
    public float timeBetweenWaves = 5f;

    [Header("Endless")]
    public bool endlessMode;
    public List<CustomerWaveItem> endlessPool = new List<CustomerWaveItem>(); // uses customer, cost, spawnChance
    public int startingBudget = 10;
    public int budgetPerWave = 5;
    public int CurrentWave { get; private set; } = -1;
    public string WaveLabel => endlessMode
        ? "Wave " + (CurrentWave + 1)
        : "Wave " + (CurrentWave + 1) + "/" + waves.Count;

    public event Action<int> WaveStarted;
    public event Action<int> WaveCompleted;
    public event Action AllWavesCompleted;

    public float minSpawnInterval = 0.1f;
    [Range(0.5f, 0.99f)] public float dayDecay = 0.5f;

    public PlayerInfo playerInfo;
    public float spawnInterval = 5;

    [SerializeField] private int currentDifficulty = 1;
    private bool spawningStopped;
    public bool SpawningStopped => spawningStopped;
    private bool started;
    private readonly Queue<GameObject> spawnQueue = new Queue<GameObject>();
    private int pendingCars;       // cars requested but not parked yet
    private bool waveActive;
    private bool allDone;
    private float nextWaveTimer;
    private Tutorial tutorial;

    [SerializeField] private GameObject tutorialCustomerPrefab;
    [SerializeField] private Transform tutorialSpawnPoint;
    [SerializeField] private GameObject tutorialTrashPrefab;
    [SerializeField] private Transform tutorialTrashPoint;
    public averageCustomer TutorialCustomer { get; private set; }

    private bool holdSpawning;
    public bool HoldSpawning
    {
        get => holdSpawning;
        set
        {
            if (holdSpawning == value) return;
            holdSpawning = value;

            // restart the spawn timer so the first customer arrives soon after the cutscene
            if (!value && started && !spawningStopped)
            {
                CancelInvoke(nameof(SpawnCustomer));
                InvokeRepeating(nameof(SpawnCustomer), 0.5f, spawnInterval);
            }
        }
    }

    private void Awake()
    {
        if (LevelSettings.EndlessMode) endlessMode = true;
        LevelSettings.EndlessMode = endlessMode;
    }

    private void OnEnable()  { PlayerInfo.DifficultyChanged += OnDifficultyChanged; }
    private void OnDisable() { PlayerInfo.DifficultyChanged -= OnDifficultyChanged; }

    private void OnDifficultyChanged(int newDifficulty)
    {
        currentDifficulty = newDifficulty;

        switch (newDifficulty)
        {
            case 0: spawnInterval = 10; break;
            case 1: spawnInterval = 8; break;
            case 2: spawnInterval = 6; break;
            case 3: spawnInterval = 4; break;
            case 4: spawnInterval = 3; break;
        }

        spawnInterval = GetInterval(spawnInterval, playerInfo.day);

        if (started && !spawningStopped)
        {
            CancelInvoke(nameof(SpawnCustomer));
            InvokeRepeating(nameof(SpawnCustomer), 1f, spawnInterval);
        }
    }

    private float GetInterval(float baseInterval, int day)
    {
        float floor = Mathf.Min(minSpawnInterval, baseInterval);
        return floor + (baseInterval - floor) * Mathf.Pow(dayDecay, Mathf.Max(0, day - 1));
    }

    private IEnumerator Start()
    {
        tutorial = FindAnyObjectByType<Tutorial>();
        playerInfo = FindAnyObjectByType<PlayerInfo>();
        OnDifficultyChanged(PlayerInfo.CurrentDifficulty);
        yield return null;

        started = true;
        InvokeRepeating(nameof(SpawnCustomer), 1f, spawnInterval);
        StartNextWave();
    }

    private void Update()
    {
        if (!started || spawningStopped || allDone) return;

        if (waveActive)
        {
            TrySpawnDriveThru();

            bool finished = spawnQueue.Count == 0 && driveThruQueue.Count == 0 && pendingCars == 0
                         && averageCustomer.ActiveCount == 0 && DriveThruCar.ActiveCount == 0;
            if (!finished) return;

            waveActive = false;
            WaveCompleted?.Invoke(CurrentWave);

            //Players must hold a passing score at the end of every wave
            if (endlessMode && playerInfo != null && playerInfo.stars < LevelSettings.StarsToWin)
            {
                allDone = true;
                StopSpawning();
                playerInfo.EndGame();   // stars are below StarsToWin, so this shows the lose screen
                return;
            }

            if (!endlessMode && CurrentWave >= waves.Count - 1)
            {
                allDone = true;
                AllWavesCompleted?.Invoke();
                return;
            }
            nextWaveTimer = timeBetweenWaves;
        }
        else if (!TutorialBlocksSpawning())
        {
            nextWaveTimer -= Time.deltaTime;
            if (nextWaveTimer <= 0f) StartNextWave();
        }
    }

    public void StartNextWave()
    {
        int index = CurrentWave + 1;
        List<GameObject> roll = BuildWave(index);

        if (roll == null || roll.Count == 0)
        {
            Debug.LogWarning("Wave " + index + " is empty or doesn't exist. Stopping waves.");
            allDone = true;
            if (!endlessMode) AllWavesCompleted?.Invoke();
            return;
        }

        CurrentWave = index;
        spawnQueue.Clear();
        driveThruQueue.Clear();
        foreach (GameObject c in roll)
        {
            if (c.GetComponent<DriveThruCar>() != null)
            {
                if (driveThruLane != null) driveThruQueue.Enqueue(c);   // no lane = skipped so the wave can still finish
            }
            else spawnQueue.Enqueue(c);
        }

        waveActive = true;
        WaveStarted?.Invoke(CurrentWave);
    }

    //Normal waves are the same every time, endless waves are rerolled
    public List<GameObject> BuildWave(int index)
    {
        var result = new List<GameObject>();

        if (endlessMode)
        {
            int budget = startingBudget + budgetPerWave * index;
            while (true)
            {
                int pick = PickAffordable(budget);
                if (pick < 0) break;
                result.Add(endlessPool[pick].customer);
                budget -= Mathf.Max(1, endlessPool[pick].cost);
            }
            return result;
        }

        if (index >= waves.Count) return null;

        foreach (CustomerWaveItem item in waves[index].items)
        {
            if (item.customer == null) continue;
            for (int i = 0; i < item.amountToBeSpawned; i++) result.Add(item.customer);
        }

        //Shuffle so the wave isn't spawned in blocks
        for (int i = result.Count - 1; i > 0; i--)
        {
            int s = UnityEngine.Random.Range(0, i + 1);
            (result[i], result[s]) = (result[s], result[i]);
        }
        return result;
    }

    //Weighted pick among items whose cost fits in the remaining budget. Returns -1 if none.
    private int PickAffordable(int budget)
    {
        float totalWeight = 0f;
        for (int i = 0; i < endlessPool.Count; i++)
        {
            if (!CanAfford(endlessPool[i], budget)) continue;
            totalWeight += endlessPool[i].spawnChance;
        }
        if (totalWeight <= 0f) return -1;

        float roll = UnityEngine.Random.value * totalWeight;
        for (int i = 0; i < endlessPool.Count; i++)
        {
            if (!CanAfford(endlessPool[i], budget)) continue;
            roll -= endlessPool[i].spawnChance;
            if (roll <= 0f) return i;
        }
        return -1;
    }

    private bool CanAfford(CustomerWaveItem item, int budget)
    {
        return item.customer != null && item.spawnChance > 0f && Mathf.Max(1, item.cost) <= budget;
    }

    private void SpawnCustomer()
    {
        if (spawningStopped || !waveActive || TutorialBlocksSpawning()) return;

        //don't send more cars than there are customers left in the queue
        if (spawnQueue.Count - pendingCars <= 0) return;

        pendingCars++;
        if (!parkingManager.TrySpawnCar()) pendingCars--;   // lot full, try again next tick
    }

    private void TrySpawnDriveThru()
    {
        if (spawningStopped || TutorialBlocksSpawning()) return;
        if (driveThruQueue.Count == 0 || driveThruLane == null || !driveThruLane.CanSpawn()) return;
        driveThruLane.Spawn(driveThruQueue.Dequeue());
    }

    private bool TutorialBlocksSpawning()
    {
        if (holdSpawning) return true;
        if (playerInfo == null || tutorial == null) return false;
        if (playerInfo.TutorialComplete) return false;
        return true;   // the tutorial spawns its own customer; normal waves wait
    }

    //Called by the car when it finishes parking
    public void SpawnCustomerAt(CarMovement car)
    {
        pendingCars = Mathf.Max(0, pendingCars - 1);

        if (spawningStopped || spawnQueue.Count == 0 || entryList.Count == 0) return;

        Transform spawn = car.CustomerSpawn;
        GameObject prefab = spawnQueue.Dequeue();
        GameObject customer = Instantiate(prefab, spawn.position, Quaternion.identity);

        averageCustomer customerScript = customer.GetComponent<averageCustomer>();
        if (customerScript == null)
        {
            Destroy(customer);
            return;
        }

        customerScript.exitPoint = spawn.gameObject;
        customerScript.rageLeaving = spawn.gameObject;
        customerScript.despawnPoint = spawn.gameObject;

        StoreFronts entry = entryList[UnityEngine.Random.Range(0, entryList.Count)];
        customerScript.storeFrontPoint = entry.storeFrontPoint;
        customerScript.entryPoint = entry.entryPoint;

        customer.AddComponent<CustomerCarLink>().car = car;
    }

    public void SpawnTutorialCustomer()
    {
        if (TutorialCustomer != null || tutorialCustomerPrefab == null || entryList.Count == 0) return;

        Transform spawn = tutorialSpawnPoint != null ? tutorialSpawnPoint : spawnPoint;
        if (spawn == null) return;

        GameObject go = Instantiate(tutorialCustomerPrefab, spawn.position, spawn.rotation);
        averageCustomer c = go.GetComponent<averageCustomer>();
        if (c == null) { Destroy(go); return; }

        c.exitPoint = spawn.gameObject;
        c.rageLeaving = spawn.gameObject;
        c.despawnPoint = spawn.gameObject;
        c.storeFrontPoint = entryList[0].storeFrontPoint;
        c.entryPoint = entryList[0].entryPoint;
        c.FreezePatience = true;   // can't rage out mid-tutorial
        TutorialCustomer = c;
    }

    public void DropTutorialTrash()
    {
        if (tutorialTrashPrefab == null || tutorialTrashPoint == null) return;
        Instantiate(tutorialTrashPrefab, tutorialTrashPoint.position, Quaternion.identity);
    }

    public void ReleaseTutorialCustomer()
    {
        if (TutorialCustomer != null) TutorialCustomer.FreezePatience = false;
    }

    public void StopSpawning()
    {
        spawningStopped = true;
        CancelInvoke(nameof(SpawnCustomer));
    }
}