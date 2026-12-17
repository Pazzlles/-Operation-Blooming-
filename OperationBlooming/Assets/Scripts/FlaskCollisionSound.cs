
using UnityEngine;

public class FlaskCollisionSound : MonoBehaviour
{
    public AudioSource audioSource;

    public float minImpactSpeed = 0.5f;
    public float cooldown = 0.15f;

    private float lastPlayTime = -10f;

    private void OnCollisionEnter(Collision collision)
    {
        float impactSpeed = collision.relativeVelocity.magnitude;

        if (impactSpeed < minImpactSpeed)
            return;

        if (Time.time - lastPlayTime < cooldown)
            return;

        audioSource.Play();
        lastPlayTime = Time.time;
    }
}
