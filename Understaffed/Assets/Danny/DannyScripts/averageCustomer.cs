using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using System;

[System.Serializable]
public class CustomerOrderItem
{
    public int stationNumber; // which station this item comes from
    public string itemName;
    public int quantity;
    public int totalPriceOfItems; // total price of this line of the order, used for scoring and refunds
    public GameObject model; // for conveyor belt
}

public class averageCustomer : MonoBehaviour, IStationCustomer
{
    // add references to line array, station spawn, difficulty
    public int difficulty;
    [SerializeField] private float audioGain = 3f;
    private float patienceTimer;
    public int rageStep = 0; // for rage movement before leaving
    private float maxPatience; // used for the patience bar fill amount in decreasePatience
    public int lineCapacity; // xavier had idea to change line cap based on difficulty

    public GameObject storeFrontPoint;
    public GameObject entryPoint;
    public GameObject rageLeaving;
    public GameObject exitPoint;
    public GameObject despawnPoint;

    private static System.Random _random = new System.Random();
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip happySound;
    [SerializeField] private AudioClip angrySound;
    [SerializeField] private AudioClip moneySound;
    [Serializable]private struct RandomAudioClip
    {
        public AudioClip clip;
        public float probability;
        public float clipVolume;
    }
    [SerializeField] private List<RandomAudioClip> randomAngryAudioClips;

    [Header("Boss")]
    public bool isBoss;
    [Tooltip("Serve time is multiplied by this at every station")]
    public float bossServeTimeMultiplier = 2.5f;
    [Tooltip("How many customers' worth of rating this one counts as (happy or angry)")]
    public int bossRatingWeight = 3;

    public bool SkipsLine => isBoss;
    public float ServeTimeMultiplier => isBoss ? Mathf.Max(0.1f, bossServeTimeMultiplier) : 1f;
    private int RatingWeight => isBoss ? Mathf.Max(1, bossRatingWeight) : 1;

    public float overflowAngerMultiplier;    // patience drains faster when over line capacity -- SCALES OFF DIFFICULTY PROPERLY NOW
    public bool refillPatienceAfterStation = false;
    public PlayerInfo playerInfo;
    public float waypointArriveRadius = 2;
    private Vector3 currentDestination;
    private bool hasDestination;
    private foodStation currentStation;

    private bool reachedDoor = false;
    private bool beingServed = false;

    public GameObject patienceBar;
    public Slider patienceSlider;
    public GameObject rageSmoke;

    public bool FreezePatience;
    private Tutorial tutorial;

    // number of customers currently alive in the scene
    public static int ActiveCount { get; private set; }
    private bool counted;

    //-----------------------------------------------------------------------
    // Order / grocery list
    public customerOrderDisplay orderDisplay;
    public int desire; // random int that determines how many items customer wants
    public List<CustomerOrderItem> order = new List<CustomerOrderItem>(); // list of items customer wants
    public List<CustomerOrderItem> collectedItems = new List<CustomerOrderItem>(); // order lines collected so far for conveyor
    [SerializeField] private int totalPriceOfItems; // total price of items in order, used for scoring
    public int TotalPrice => totalPriceOfItems;

    //-----------------------------------------------------------------------

    private enum CustomerState
    {
        entering,
        toCurrentLineEnd,
        inLine,
        atStation,
        rage,
        leaving   // normal exit
    }

    private CustomerState currentState;
    private NavMeshAgent agent;

    private void OnEnable()
    {
        PlayerInfo.DifficultyChanged += OnDifficultyChanged;
    }

    private void OnDestroy()
    {
        PlayerInfo.DifficultyChanged -= OnDifficultyChanged;
        if (counted) ActiveCount = Mathf.Max(0, ActiveCount - 1);
    }

    private void Start()
    {
        if (audioSource != null)
        {
            VoiceGain gainFilter = audioSource.GetComponent<VoiceGain>();
            if (gainFilter == null) gainFilter = audioSource.gameObject.AddComponent<VoiceGain>();
            gainFilter.gain = audioGain;
        }
        ActiveCount++;
        counted = true;

        if (playerInfo == null) playerInfo = FindAnyObjectByType<PlayerInfo>();
        tutorial = FindAnyObjectByType<Tutorial>();
        agent = GetComponent<NavMeshAgent>();

        if (orderDisplay == null) orderDisplay = GetComponentInChildren<customerOrderDisplay>(true);

        OnDifficultyChanged(PlayerInfo.CurrentDifficulty);
        rollDesire();
        generateOrder();

        Debug.Log("After generateOrder: desire = " + desire + ", order.Count = " + order.Count);

        if (order.Count == 0)
        {
            // No stations available: the customer will just go to checkout / leave instead of freezing
            Debug.LogWarning(gameObject.name + " has an EMPTY order.");
        }
        else if (orderDisplay != null)
        {
            orderDisplay.UpdateDisplay();
        }

        // deals with stopping in line
        agent.stoppingDistance = Mathf.Max(agent.stoppingDistance, 0.3f);

        changeState(CustomerState.entering);
    }

    private void OnDifficultyChanged(int newDifficulty)
    {
        difficulty = newDifficulty;
        switch (difficulty)
        {
            default:
                overflowAngerMultiplier = 1.1f;
                maxPatience = 40;
                break;
            case 1:
                overflowAngerMultiplier = 1.5f;
                maxPatience = 30;
                break;
            case 2:
                overflowAngerMultiplier = 2f;
                maxPatience = 25;
                break;
            case 3:
                overflowAngerMultiplier = 4f;
                maxPatience = 15;
                break;
            case 4:
                overflowAngerMultiplier = 10f;
                maxPatience = 10;
                break;
        }

        patienceTimer = maxPatience;
    }

    private void Update()
    {
        // update's currentState switch holds checks for each state and what to do when they reach their destination
        switch (currentState)
        {
            case CustomerState.entering:
                agent.autoBraking = false;
                if (!reachedDoor && hasReachedDestination())
                {
                    reachedDoor = true;
                    moveTo(entryPoint.transform);
                }
                else if (reachedDoor && hasReachedDestination())
                {
                    changeState(CustomerState.toCurrentLineEnd);
                    reachedDoor = false;
                }
                break;

            case CustomerState.toCurrentLineEnd:
                agent.autoBraking = true;
                if (hasReachedDestination())
                {
                    changeState(CustomerState.inLine);
                }
                break;

            case CustomerState.inLine:
                agent.autoBraking = true;
                decreasePatience();
                break;

            case CustomerState.atStation:
                agent.autoBraking = true;
                decreasePatience(); // employee interaction capable, patience stops decreasing
                break;

            case CustomerState.leaving:
            case CustomerState.rage:
                agent.autoBraking = false;
                if (hasReachedDestination())
                {
                    if (rageStep == 0)
                    {
                        rageStep = 1;
                        moveTo(exitPoint.transform);
                    }
                    else if (rageStep == 1)
                    {
                        rageStep = 2;
                        moveTo(despawnPoint.transform);
                    }
                    else if (rageStep == 2)
                    {
                        Destroy(gameObject);
                    }
                }
                break;
        }
    }

    private void changeState(CustomerState newState)
    {
        currentState = newState;

        switch (currentState)
        {
            case CustomerState.entering:
                Debug.Log("Entering");
                agent.autoBraking = false;
                reachedDoor = false;
                moveTo(storeFrontPoint.transform);
                break;

            case CustomerState.toCurrentLineEnd:
                Debug.Log("Going to line end");
                agent.autoBraking = true;
                currentStation = PickStation();
                if (currentStation == null)
                {
                    Debug.LogWarning("No checkout found: add a foodStation on an object with no WorkStation.");
                    changeState(CustomerState.leaving);
                    break;
                }
                currentStation.addCustomer(this);
                if (FreezePatience && tutorial != null) tutorial.NotifyAction(TutorialAction.CustomerArrived);

                Vector3 myLinePosition = currentStation.GetPositionForCustomer(this);
                moveToPosition(myLinePosition);
                break;

            case CustomerState.inLine:
                agent.autoBraking = true;
                Debug.Log("In line");
                decreasePatience();
                break;

            case CustomerState.atStation:
                agent.autoBraking = true;
                Debug.Log("At station");
                decreasePatience();
                // employee can interact with customer and sell item (patience stops going down while being helped)
                break;

            case CustomerState.rage:
                agent.autoBraking = false;
                Debug.Log("Rage");
                rageStep = 0;
                rageSmoke.SetActive(true);
                for (int w = 0; w < RatingWeight; w++) playerInfo.Result(0, 0f);   // boss counts extra
                int roll = _random.Next(1, 4);

                if (roll ==1 || roll == 2)
                {
                    SelectRandomAngryAudioClip();
                }

                patienceBar.SetActive(false);
                beingServed = false;
                if (currentStation != null) currentStation.removeCustomer(this);
                currentStation = null;

                moveTo(rageLeaving.transform);
                break;

            case CustomerState.leaving:
                agent.autoBraking = false;
                Debug.Log("Leaving");
                patienceBar.SetActive(false);
                if (orderDisplay != null) orderDisplay.gameObject.SetActive(false);   // order is finished, hide the bubble
                rageStep = 1;   // skips rageLeaving: goes exitPoint then despawnPoint
                moveTo(exitPoint.transform);
                break;
        }
    } // changeState handles the logic for each state and what to do when first entering that state

    private void SelectRandomAngryAudioClip()
    {
        float totalProbability = randomAngryAudioClips.Sum(clip => clip.probability);
        float randomValue = UnityEngine.Random.Range(0f, totalProbability);
        float cumulativeProbability = 0f;

        foreach (var clip in randomAngryAudioClips)
        {
            cumulativeProbability += clip.probability;
            if (randomValue <= cumulativeProbability)
            {
                audioSource.PlayOneShot(clip.clip, clip.clipVolume);
                return;
            }
        }
    }

    private void decreasePatience()
    {
        if (beingServed)
        {
            return; // patience does not decrease while being served
        }

        patienceBar.SetActive(true);
        if (FreezePatience) return;

        float mult = (currentStation != null && currentStation.IsOverflowing(this)) ? overflowAngerMultiplier : 1f;
        patienceTimer -= Time.deltaTime * mult;

        patienceSlider.value = patienceTimer / maxPatience;

        if (patienceTimer <= 0)
        {
            patienceTimer = 0;
            patienceSlider.value = 0;

            changeState(CustomerState.rage);
        }
    }

    public bool IsInStore =>
        currentState == CustomerState.toCurrentLineEnd ||
        currentState == CustomerState.inLine ||
        currentState == CustomerState.atStation;

    // used by foodStation to know when the front customer has actually arrived
    public bool IsAtLineSpot => currentState == CustomerState.inLine && hasReachedDestination();

    // called by foodStation while this customer is being helped (pauses patience)
    public void SetBeingServed(bool served)
    {
        beingServed = served;
    }

    // picks the station for the next item on the list, then the shortest checkout when the list is empty
    private foodStation PickStation()
    {
        Debug.Log("PickStation called, order.Count = " + order.Count);

        // go through the list in order; skip items whose station no longer exists
        foreach (CustomerOrderItem item in order)
        {
            foodStation orderedStation = foodStation.AllStations.FirstOrDefault(
                s => !s.isCheckout && s.stationNumber == item.stationNumber);

            if (orderedStation != null) return orderedStation;
        }

        // drive-thru checkouts are for cars only
        return foodStation.AllStations
            .Where(s => s.isCheckout && !s.isDriveThru)
            .OrderBy(s => s.Count)
            .FirstOrDefault();
    }

    // called by foodStation when a customer finishes being served
    public void OnServiceFinished(foodStation station)
    {
        beingServed = false;

        if (station.isCheckout)
        {
            currentStation = null;
            changeState(CustomerState.leaving);

            float graceSeconds = 3f;
            float patienceRatio = Mathf.Clamp01((patienceTimer + graceSeconds) / maxPatience);

            int payout = totalPriceOfItems * 10;   // matches the $ shown on the bubble
            playerInfo.Result(payout, patienceRatio);
            for (int w = 1; w < RatingWeight; w++) playerInfo.Result(0, patienceRatio);   // boss counts extra
            Debug.Log($"Checkout: paid={payout}, satisfaction={patienceRatio:F2}");

            // Money visuals at the cashier
            moneyPopupSpawner.SpawnUIPopup(payout);
            moneyPopupSpawner.SpawnWorldPopup(payout, station.transform.position);

            // add item visuals on register conveyor for each item on list * quantity

            int roll = _random.Next(1, 9);
            if (roll == 1 || roll == 2)
            {
                audioSource.PlayOneShot(happySound, 0.3f);
            }
            if (roll == 8 || roll == 9)
            {
                audioSource.PlayOneShot(moneySound, 0.3f);
            }
            return;
        }

        // remember item models before clearing order
        collectedItems.AddRange(order.FindAll(item => item.stationNumber == station.stationNumber));

        // remove the finished item(s) from the list and refresh the display
        order.RemoveAll(orderItem => orderItem.stationNumber == station.stationNumber);
        if (orderDisplay != null) orderDisplay.UpdateDisplay();

        currentStation = null;
        //if (refillPatienceAfterStation) patienceTimer = maxPatience;

        changeState(CustomerState.toCurrentLineEnd);   // picks the next station or checkout
    }

    private bool hasReachedDestination()
    {
        if (agent.pathPending) return false;

        if (currentState == CustomerState.entering && hasDestination ||
            currentState == CustomerState.leaving && hasDestination)
        {
            Vector3 delta = currentDestination - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= waypointArriveRadius) return true;
        }

        if (agent.remainingDistance > agent.stoppingDistance) return false;
        return !agent.hasPath || agent.velocity.sqrMagnitude < 0.01f;
    }

    private void rollDesire()
    {
        // difficulty affects how many items a customer could ask for (difficulty is 0-4)
        switch (difficulty)
        {
            case 0: desire = UnityEngine.Random.Range(1, 3); break;
            case 1: desire = UnityEngine.Random.Range(1, 5); break;
            case 2: desire = UnityEngine.Random.Range(1, 6); break;
            case 3: desire = UnityEngine.Random.Range(1, 7); break;
            default: desire = UnityEngine.Random.Range(1, 9); break;
        }
    }

    private void generateOrder()
    {
        order.Clear();
        totalPriceOfItems = 0;   // reset

        List<foodStation> openStations = foodStation.AllStations.FindAll(
            station => !station.isCheckout && station.gameObject.activeInHierarchy && station.items.Count > 0
        );

        if (openStations.Count == 0)
        {
            Debug.LogError("generateOrder: No open food stations available!");
            return;
        }

        for (int i = 0; i < desire; i++)
        {
            foodStation pick = openStations[UnityEngine.Random.Range(0, openStations.Count)];
            StationItem wanted = pick.items[UnityEngine.Random.Range(0, pick.items.Count)]; // finds a random item from the station's list of items

            CustomerOrderItem existingOrderItem =
                order.Find(orderItem => orderItem.stationNumber == pick.stationNumber && orderItem.itemName == wanted.itemName);

            if (existingOrderItem != null)
            {
                existingOrderItem.quantity++;
                existingOrderItem.totalPriceOfItems += wanted.price;
            }
            else
            {
                order.Add(new CustomerOrderItem
                {
                    stationNumber = pick.stationNumber,
                    itemName = wanted.itemName,
                    quantity = 1,
                    totalPriceOfItems = wanted.price,
                    model = wanted.itemModel
                });
            }

            totalPriceOfItems += wanted.price;   // customer's running total
        }
    }

    private void moveTo(Transform destination)
    {
        currentDestination = destination.position;
        hasDestination = true;
        agent.SetDestination(destination.position);
    } // for movement to transform points

    private void moveToPosition(Vector3 destination)
    {
        currentDestination = destination;
        hasDestination = true;
        agent.SetDestination(destination);
    } // for movement in line

    public void moveToLinePosition(Vector3 position)
    {
        moveToPosition(position);
    } // to move up in line when someone leaves

    // number of items this customer needs from a station (all items at checkout)
    public int QuantityFor(foodStation station)
    {
        if (station.isCheckout) return desire;

        int total = 0;
        foreach (CustomerOrderItem item in order)
        {
            if (item.stationNumber == station.stationNumber)
                total += item.quantity;
        }
        return Mathf.Max(1, total);
    }

    // items a conveyor at this station will show
    public List<CustomerOrderItem> ItemsFor(foodStation station)
    {
        if (station.isCheckout) return collectedItems;
        return order.FindAll(item => item.stationNumber == station.stationNumber);
    }

    //Repick the next station or checkout
    public void OnStationRemoved(foodStation station)
    {
        if (currentStation != station) return;
        beingServed = false;
        currentStation = null;
        if (currentState == CustomerState.inLine ||
            currentState == CustomerState.toCurrentLineEnd ||
            currentState == CustomerState.atStation)
            changeState(CustomerState.toCurrentLineEnd);
    }

    //No order for station anymore drop the order
    public void DropOrderFor(int stationNumber)
    {
        collectedItems.AddRange(order.FindAll(item => item.stationNumber == stationNumber));
        int removedPrice = 0, removedQty = 0;
        order.RemoveAll(i =>
        {
            if (i.stationNumber != stationNumber) return false;
            removedPrice += i.totalPriceOfItems;
            removedQty += i.quantity;
            return true;
        });
        totalPriceOfItems -= removedPrice;
        desire = Mathf.Max(0, desire - removedQty);
        if (orderDisplay != null) orderDisplay.UpdateDisplay();
    }

    //Change order items
    public void RenameOrderItems(int stationNumber, string newName)
    {
        foreach (var i in order) if (i.stationNumber == stationNumber) i.itemName = newName;
        if (orderDisplay != null) orderDisplay.UpdateDisplay();
    }
}