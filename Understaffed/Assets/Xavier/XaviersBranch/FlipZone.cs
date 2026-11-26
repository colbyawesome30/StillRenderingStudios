using UnityEngine;

/// <summary>
/// Put this on an object with a Collider. When the RV enters, the hexagon(s)
/// assigned below flip over. The collider is set to "Is Trigger" automatically
/// when you add the component.
/// </summary>
[RequireComponent(typeof(Collider))]
public class FlipZone : MonoBehaviour
{
    [Tooltip("Hexagons to flip. If empty, uses a HexagonFlipper on this object or its parents.")]
    [SerializeField] private HexagonFlipper[] hexagons;

    [Tooltip("Tag on your RV (the tag must exist in Tags & Layers).")]
    [SerializeField] private string rvTag = "Player";

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Awake()
    {
        if (hexagons == null || hexagons.Length == 0)
            hexagons = GetComponentsInParent<HexagonFlipper>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsRV(other)) return;

        foreach (HexagonFlipper hex in hexagons)
        {
            if (hex != null) hex.Flip();
        }
    }

    private bool IsRV(Collider other)
    {
        if (other.CompareTag(rvTag)) return true;
        if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(rvTag)) return true;
        return other.transform.root.CompareTag(rvTag);
    }
}