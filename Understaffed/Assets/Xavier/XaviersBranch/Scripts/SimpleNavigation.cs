using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class SimpleNavigation : MonoBehaviour
{
    private NavMeshAgent agent;
    private Transform spawnPoint;
    private System.Action onArrivedAtSpawn;
    private UpgradeManager targetStation;
    private WorkStation targetWorkStation;
    private WorkStation attendedStation;
    private float stoppedTimer;
    private SpriteRenderer spriteRenderer;
    public bool IsSuspended { get; set; }
    public bool workerLeftOrRight { get; set; }

    public bool IdleFront { get; private set; }

    private const float arriveTolerance = 0.1f;
    private const float stuckTime = 0.75f;

    public enum NavState { MovingToStation, MovingToSpawn, Idle }
    public NavState State { get; private set; } = NavState.Idle;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.stoppingDistance = 0.1f;
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void OnDisable() => SetStationAttended(false);

    public void Initialize(Transform spawn) => spawnPoint = spawn;

    //Mark the station this worker is standing at as attended (or not)
    private void SetStationAttended(bool attended)
    {
        if (attended)
        {
            if (targetStation == null || !targetStation.HasRealWorker) return;

            if (attendedStation == null)
                attendedStation = WorkStation.All.Find(s => s.upgradeManager == targetStation);

            if (attendedStation != null) attendedStation.SetAttended(true);
        }
        else if (attendedStation != null)
        {
            attendedStation.SetAttended(false);
            attendedStation = null;
        }
    }

    //Go to work station
    public void GoToStation(Transform stationTarget, UpgradeManager station)
    {
        SetStationAttended(false); // must run before targetStation changes
        targetStation = station;
        targetWorkStation = WorkStation.All.Find(s => s.upgradeManager == station);
        onArrivedAtSpawn = null;
        State = NavState.MovingToStation;
        stoppedTimer = 0f;
        ResetIdleOrientation();
        agent.isStopped = false;
        agent.SetDestination(stationTarget.position);
    }

    //Called when the worker is picked up: forget the old station completely
    public void DetachFromStation()
    {
        SetStationAttended(false);
        targetStation = null;
        targetWorkStation = null;
        State = NavState.Idle;
        workerLeftOrRight = false;
        ResetIdleOrientation();
    }

    //Go back and despawn
    public void ReturnToSpawnAndDespawn(System.Action onArrived)
    {
        SetStationAttended(false);
        targetStation = null;
        targetWorkStation = null;
        onArrivedAtSpawn = onArrived;
        State = NavState.MovingToSpawn;
        stoppedTimer = 0f;
        ResetIdleOrientation();
        agent.isStopped = false;
        agent.SetDestination(spawnPoint.position);
    }

    private void Update()
    {
        if (IsSuspended) return;

        //While idle at a station, always match the station's current facing
        if (State == NavState.Idle)
        {
            if (targetStation != null) SetIdleOrientation();
            return;
        }

        if (agent.pathPending) return;

        bool stopped = !agent.hasPath || agent.velocity.sqrMagnitude < 0.01f;
        stoppedTimer = stopped ? stoppedTimer + Time.deltaTime : 0f;

        bool arrived = stopped &&
                       (agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, arriveTolerance)
                        || stoppedTimer >= stuckTime);

        if (!arrived) return;

        if (State == NavState.MovingToSpawn)
        {
            State = NavState.Idle;
            onArrivedAtSpawn?.Invoke();
            onArrivedAtSpawn = null;
        }
        else
        {
            State = NavState.Idle;
            SetIdleOrientation();
            SetStationAttended(true);
        }
    }

    public void SetIdleOrientation()
    {
        IdleFront = targetWorkStation != null && targetWorkStation.idleFront;

        //Clear any leftover walking flip so only the station flag decides facing
        if (spriteRenderer != null) spriteRenderer.flipX = false;

        if (IdleFront)
        {
            transform.localScale = Vector3.one;
            return;
        }

        if (targetStation != null)
            workerLeftOrRight = targetStation.workerLeftOrRight;

        transform.localScale = new Vector3(workerLeftOrRight ? -1f : 1f, 1f, 1f);
    }

    public void ResetIdleOrientation()
    {
        IdleFront = false;
        transform.localScale = Vector3.one;
    }
}