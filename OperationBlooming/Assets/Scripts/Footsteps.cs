using UnityEngine;

public class Footsteps : MonoBehaviour
{
    public AudioSource audioSource;
    public CharacterController characterController;

    private Vector3 lastCenter;

    void Start()
    {
        lastCenter = characterController.center;
    }

    void Update()
    {
        Vector3 currentCenter = characterController.center;

        Vector3 movement = currentCenter - lastCenter;
        movement.y = 0;

        if (movement.magnitude > 0.001f)
        {
            if (!audioSource.isPlaying)
                audioSource.Play();
        }
        else
        {
            if (audioSource.isPlaying)
                audioSource.Stop();
        }

        lastCenter = currentCenter;
    }
}