using UnityEngine;

public class VoiceGain : MonoBehaviour
{
    public float gain = 3f;

    private void OnAudioFilterRead(float[] data, int channels)
    {
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);
        }
    }
}