using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;            // 플레이어 Transform

    [Header("거리 & 높이")]
    public float distance = 5f;
    public float height   = 2f;

    [Header("마우스 감도")]
    public float sensitivityX = 3f;
    public float sensitivityY = 2f;

    [Header("수직 각도 제한")]
    public float minVerticalAngle = -20f;
    public float maxVerticalAngle =  60f;

    private float yaw;    // 수평 회전
    private float pitch;  // 수직 회전

    void Start()
    {
        yaw   = transform.eulerAngles.y;
        pitch = transform.eulerAngles.x;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    // 플레이어 이동 이후 처리하기 위해 LateUpdate 사용
    void LateUpdate()
    {
        if (target == null) return;

        // 마우스 입력으로 시점 회전
        yaw   += Input.GetAxis("Mouse X") * sensitivityX;
        pitch -= Input.GetAxis("Mouse Y") * sensitivityY;
        pitch  = Mathf.Clamp(pitch, minVerticalAngle, maxVerticalAngle);

        // 카메라 위치 계산
        Quaternion rotation   = Quaternion.Euler(pitch, yaw, 0f);
        Vector3    pivotPoint = target.position + Vector3.up * height;

        transform.position = pivotPoint - rotation * Vector3.forward * distance;
        transform.LookAt(pivotPoint);
    }
}