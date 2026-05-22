using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    //  Inspector 노출 변수
    [Header("이동 속도 (Inspector에서 실시간 변경 가능)")]
    public float walkSpeed = 3f;        // 걷기 속도 변수
    public float runSpeed  = 6f;        // 달리기 속도 변수

    [Header("점프 (Inspector에서 실시간 변경 가능)")]
    public float jumpForce = 6f;        // 점프 세기 변수 — 값 바꾸면 즉시 반영

    [Header("지상 판정")]
    public Transform groundCheck;       // 발 위치 오브젝트
    public float     groundCheckRadius = 0.15f;
    public LayerMask groundLayer;       // 지면 레이어

    [Header("회전 속도")]
    [Tooltip("값이 클수록 방향 전환이 빠릅니다. 0 = 즉시 회전")]
    public float rotationSpeed = 20f;   // 0으로 설정하면 즉시 회전

    [Header("카메라")]
    public Transform cameraTransform;

    //  내부 변수
    private Rigidbody rb;
    private Animator  animator;

    private Vector2 moveInput;
    private Vector3 moveDir;        // 현재 프레임 이동 방향 (캐시)
    private bool    isGrounded;
    private bool    wasGrounded;    // 이전 프레임 지상 상태 (Fall 감지용)
    private bool    jumpRequested;

    // 낙하 판정용: 점프 후 상승이 끝나고 하강 시작할 때 Fall 처리
    private bool isFalling => !isGrounded && rb.linearVelocity.y < -0.1f;

    // Animator 파라미터 해시 (문자열 비교 대신 int 사용 — 성능 최적화)
    private static readonly int HashSpeed      = Animator.StringToHash("Speed");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashIsFalling  = Animator.StringToHash("IsFalling");
    private static readonly int HashJump       = Animator.StringToHash("Jump");

    //  초기화
    void Awake()
    {
        rb       = GetComponent<Rigidbody>();
        animator = GetComponent<Animator>();

        rb.freezeRotation = true; // 물리 엔진이 캐릭터를 넘어뜨리지 않도록
    }

    //  매 프레임: 입력 / 회전 / 애니메이션
    void Update()
    {
        // ── 입력
        // GetAxisRaw: 스무딩 없이 -1 / 0 / 1 즉시 반환 → 방향 전환 끊김 없음
        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        // ── 지상 판정
        wasGrounded = isGrounded;
        Vector3 checkPos = groundCheck
            ? groundCheck.position
            : transform.position + Vector3.down * 0.9f;

        isGrounded = Physics.CheckSphere(checkPos, groundCheckRadius, groundLayer,
                        QueryTriggerInteraction.Ignore);

        // ── 점프 요청 (지상에 있을 때만)
        if (Input.GetButtonDown("Jump") && isGrounded)
            jumpRequested = true;

        // ── 이동 방향 계산 (카메라 기준)
        moveDir = CalcMoveDirection();

        // ── 캐릭터 회전
        //    입력이 있는 순간 새 방향으로 즉시 or 빠르게 회전
        //    → 이전 방향을 유지하는 현상 없음
        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir);

            transform.rotation = rotationSpeed <= 0f
                ? targetRot  // 즉시 회전
                : Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        // 애니메이션 파라미터 갱신
        UpdateAnimator();
    }

    //  이동 , 점프
    void FixedUpdate()
    {
        // ── 이동
        //    Y축(중력/점프)은 Rigidbody에 완전히 위임
        //    XZ 속도만 매 FixedUpdate에서 덮어쓰기
        //    → 입력 변경 즉시 새 방향으로 이동, 관성 없음
        bool  isRunning  = Input.GetKey(KeyCode.LeftShift);
        float speed      = isRunning ? runSpeed : walkSpeed;  // ← 변수 사용

        Vector3 newVel   = moveDir * speed;
        newVel.y         = rb.linearVelocity.y;  // 수직 속도 보존
        rb.linearVelocity = newVel;

        // ── 점프
        if (jumpRequested)
        {
            // 수직 속도를 0으로 초기화한 뒤 Impulse 적용 → 점프 높이 일정
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);  // ← jumpForce 변수 사용
            animator.SetTrigger(HashJump);
            jumpRequested = false;
        }
    }

    //  카메라 기준 이동 방향 계산
    private Vector3 CalcMoveDirection()
    {
        if (cameraTransform == null || moveInput.sqrMagnitude < 0.001f)
            return Vector3.zero;

        Vector3 forward = cameraTransform.forward;
        Vector3 right   = cameraTransform.right;

        // 경사면에서도 수평 이동이 되도록 Y 성분 제거
        forward.y = 0f;
        right.y   = 0f;
        forward.Normalize();
        right.Normalize();

        // 입력이 바뀌면 이 벡터도 즉시 바뀜 → 방향 전환 즉시 반영
        return (forward * moveInput.y + right * moveInput.x).normalized;
    }

    //  Animator 파라미터 설정
    //  파라미터 4개: Speed(Float) / IsGrounded(Bool) / IsFalling(Bool) / Jump(Trigger)
    private void UpdateAnimator()
    {
        bool  isRunning = Input.GetKey(KeyCode.LeftShift);

        // Speed: 0 = Idle, 0.5 = Walk, 1 = Run
        float targetSpeed = moveInput.sqrMagnitude > 0.001f
            ? (isRunning ? 1f : 0.5f)
            : 0f;

        // 댐핑으로 부드럽게 전환 (0.1f = 전환 속도)
        animator.SetFloat(HashSpeed,      targetSpeed, 0.08f, Time.deltaTime);
        animator.SetBool (HashIsGrounded, isGrounded);
        animator.SetBool (HashIsFalling,  isFalling);
        // Jump Trigger는 FixedUpdate에서 점프 시 직접 호출
    }

    //  지상 판정 구체 시각화
    void OnDrawGizmosSelected()
    {
        Vector3 pos = groundCheck
            ? groundCheck.position
            : transform.position + Vector3.down * 0.9f;

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(pos, groundCheckRadius);
    }
}