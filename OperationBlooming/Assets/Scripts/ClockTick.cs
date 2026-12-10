
using UnityEngine;
using System.Collections;

public class ClockTick : MonoBehaviour
{
    public AudioSource audioSource;

    public void StartTicking()
    {
        StopAllCoroutines();
        StartCoroutine(PlayTicks());
    }

    IEnumerator PlayTicks()
    {
        float elapsed = 0f;

        while (elapsed < 10f)
        {
            float remaining = 10f - elapsed;
            float interval;

            if (remaining > 6f)
                interval = 1f;
            else if (remaining > 3f)
                interval = 0.7f;
            else
                interval = 0.4f;

            audioSource.Play();

            float wait = Mathf.Min(interval, remaining);
            yield return new WaitForSeconds(wait);
            elapsed += wait;
        }
    }
}
