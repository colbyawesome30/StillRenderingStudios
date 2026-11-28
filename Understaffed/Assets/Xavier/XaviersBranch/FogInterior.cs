using UnityEngine;

[ExecuteAlways]
public class FogInteriorVolumes : MonoBehaviour
{
    public Material fogMaterial;
    public BoxCollider[] interiors;

    readonly Vector4[] mins = new Vector4[8];
    readonly Vector4[] maxs = new Vector4[8];

    void Update()
    {
        if (!fogMaterial) return;
        int count = Mathf.Min(interiors.Length, 8);
        for (int i = 0; i < count; i++)
        {
            if (!interiors[i]) continue;
            Bounds b = interiors[i].bounds;
            mins[i] = b.min;
            maxs[i] = b.max;
        }
        fogMaterial.SetVectorArray("_InteriorMin", mins);
        fogMaterial.SetVectorArray("_InteriorMax", maxs);
        fogMaterial.SetInt("_InteriorCount", count);
    }
}