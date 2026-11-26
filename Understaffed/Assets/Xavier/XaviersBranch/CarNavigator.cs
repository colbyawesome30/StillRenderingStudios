using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class CarNavigator : MonoBehaviour
{
    [SerializeField] private float maxSpeed = 6f;
    [SerializeField] private float acceleration = 8f;
    [SerializeField] private float turnSpeed = 120f;
    [SerializeField, Range(0.05f, 1f)] private float minSpeedWhenTurning = 0.25f;
    [SerializeField] private float stopDistance = 0.3f;
    [SerializeField] private float sampleRadius = 2f;
    [SerializeField] private Vector3 modelRotation = Vector3.zero;
    [SerializeField] private float facingOffset = 0f;
    [SerializeField] private GameObject destinationMarker;

    public bool IsDriving { get; private set; }
    public event Action Arrived;

    private NavMeshAgent _agent;
    private Quaternion _modelOffset;
    private Quaternion _inverseModelOffset;

    private void Reset()
    {
        modelRotation = new Vector3(transform.eulerAngles.x, 0f, 0f);
    }

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _modelOffset = Quaternion.Euler(0f, facingOffset, 0f) * Quaternion.Euler(modelRotation);
        _inverseModelOffset = Quaternion.Inverse(_modelOffset);
        _agent.updateRotation = false;
        _agent.speed = maxSpeed;
        _agent.acceleration = acceleration;
        _agent.stoppingDistance = stopDistance;
        _agent.autoBraking = true;

        if (destinationMarker != null) destinationMarker.SetActive(false);
    }

    public bool DriveTo(Vector3 worldPoint)
    {
        if (!_agent.isOnNavMesh)
        {
            return false;
        }

        if (!NavMesh.SamplePosition(worldPoint, out NavMeshHit navHit, sampleRadius, NavMesh.AllAreas))
            return false;

        _agent.isStopped = false;
        if (!_agent.SetDestination(navHit.position)) return false;

        IsDriving = true;

        if (destinationMarker != null)
        {
            destinationMarker.transform.position = navHit.position + Vector3.up * 0.02f;
            destinationMarker.SetActive(true);
        }

        return true;
    }

    public void Stop()
    {
        if (_agent.isOnNavMesh) _agent.ResetPath();
        FinishDriving(false);
    }

    private void Update()
    {
        if (!IsDriving) return;

        //Impossible path
        if (!_agent.pathPending && _agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            Stop();
            return;
        }

        //Arrived
        if (!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.05f)
        {
            _agent.ResetPath();
            FinishDriving(true);
            return;
        }

        Vector3 desired = _agent.desiredVelocity;
        desired.y = 0f;
        if (desired.sqrMagnitude < 0.0001f) return;

        Vector3 dir = desired.normalized;

        //Turn toward where the RV wants to go
        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up) * _modelOffset;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);

        Vector3 heading = (transform.rotation * _inverseModelOffset) * Vector3.forward;
        float alignment = Mathf.Clamp01(Vector3.Dot(heading, dir));
        _agent.speed = maxSpeed * Mathf.Lerp(minSpeedWhenTurning, 1f, alignment);
    }

    private void FinishDriving(bool arrived)
    {
        IsDriving = false;
        if (destinationMarker != null) destinationMarker.SetActive(false);
        if (arrived) Arrived?.Invoke();
    }
}