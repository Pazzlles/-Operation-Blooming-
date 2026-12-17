
using UnityEngine;
using System.Collections;

public class ClockTick : MonoBehaviour
{
    public AudioSource audioSource;

    void Start()
    {
        StartCoroutine(WaitBeforeTicking());
    }

    IEnumerator WaitBeforeTicking()
    {
        yield return new WaitForSeconds(60f);
        StartTicking();
    }

    public void StartTicking()
    {
        StopAllCoroutines();
        StartCoroutine(PlayTicks());
    }

    IEnumerator PlayTicks()
    {
        float elapsed = 0f;

        while (elapsed < 30f)
        {
            float remaining = 30f - elapsed;
            float interval;

            if (remaining > 15f)
                interval = 1f;
            else if (remaining > 5f)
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
