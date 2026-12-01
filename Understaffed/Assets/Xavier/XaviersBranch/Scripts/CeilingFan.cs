using UnityEngine;

public class CeilingFan : MonoBehaviour
{
    public Transform blades;
    //Shadow under fan
    public Light cookieLight;     
    public float rpm = 10f;
    public float flickerAmount = 0.15f;
    float baseIntensity;

    void Start() { if (cookieLight) baseIntensity = cookieLight.intensity; }

    void Update()
    {
        float deg = rpm * 6f * Time.deltaTime;
        blades.Rotate(0f, deg, 0f, Space.Self);
        if (cookieLight)
        {
            cookieLight.transform.Rotate(0f, 0f, deg, Space.Self);
            cookieLight.intensity = baseIntensity *
                (1f + (Mathf.PerlinNoise(Time.time * 3f, GetEntityId().GetHashCode()) - 0.5f) * flickerAmount);
        }
    }
}