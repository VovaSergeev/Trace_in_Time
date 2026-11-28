
using UnityEngine;

public class WaterFloating : MonoBehaviour
{
    [Header("Vertical Movement")]
    public float floatAmplitude = 0.15f;
    public float floatSpeed = 1f;

    [Header("Rotation")]
    public float tiltAmount = 5f;
    public float tiltSpeed = 0.7f;

    [Header("Horizontal Movement")]
    public float moveAmplitude = 0.05f;
    public float moveSpeed = 0.5f;

    private Vector3 startPosition;
    private Quaternion startRotation;

    private void Start()
    {
        startPosition = transform.localPosition;
        startRotation = transform.localRotation;
    }

    private void Update()
    {
        float time = Time.time;


        float y = Mathf.Sin(time * floatSpeed) * floatAmplitude;


        float x = Mathf.Sin(time * moveSpeed) * moveAmplitude;
        float z = Mathf.Cos(time * moveSpeed * 0.7f) * moveAmplitude;

        transform.localPosition = startPosition + new Vector3(x, y, z);


        float rotX = Mathf.Sin(time * tiltSpeed) * tiltAmount;
        float rotZ = Mathf.Cos(time * tiltSpeed * 0.8f) * tiltAmount;
        float rotY = Mathf.Sin(time * tiltSpeed * 0.5f) * tiltAmount;

        transform.localRotation = startRotation *
            Quaternion.Euler(rotX, rotY, rotZ);
    }
}
