
using UnityEngine;
using System.Collections;

public class SirenSound : MonoBehaviour
{
    public AudioSource audioSource;

    void Start()
    {
        StartCoroutine(PlaySiren());
    }

    IEnumerator PlaySiren()
    {
        yield return new WaitForSeconds(60f);

        audioSource.Play();
    }
}
