using UnityEngine;
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;
    float yaw, pitch = 17;
    void LateUpdate()
    {
        if (target == null) return;
        if (InhumanityGame.Instance != null && InhumanityGame.Instance.started)
        {
            yaw += Input.GetAxis("Mouse X") * InhumanityGame.Instance.sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * InhumanityGame.Instance.sensitivity, -20, 65);
        }
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
        Vector3 pivot = target.position + Vector3.up * 1.45f;
        Vector3 desired = pivot - rot * Vector3.forward * InhumanityGame.Instance.cameraDistance;
        if (Physics.Linecast(pivot, desired, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.transform != target && !hit.transform.IsChildOf(target)) desired = hit.point + (pivot - desired).normalized * 0.2f;
        transform.position = Vector3.Lerp(transform.position, desired, Time.deltaTime * 16);
        transform.rotation = rot;
    }
}
