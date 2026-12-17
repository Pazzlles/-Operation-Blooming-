
using UnityEngine;
using System.Collections;

public class RandomSoundPlayer : MonoBehaviour
{
    public AudioSource audioSource;

    public float minInterval = 8f;
    public float maxInterval = 20f;

    private static bool isAnySoundPlaying = false;

    void Start()
    {
        StartCoroutine(PlayRandomSounds());
    }

    IEnumerator PlayRandomSounds()
    {
        while (true)
        {
            float waitTime = Random.Range(minInterval, maxInterval);
            yield return new WaitForSeconds(waitTime);

            // Ждём, пока другой случайный звук закончится
            while (isAnySoundPlaying)
                yield return null;

            isAnySoundPlaying = true;

            audioSource.Play();

            // Ждём окончания текущего звука
            while (audioSource.isPlaying)
                yield return null;

            isAnySoundPlaying = false;
        }
    }
}
