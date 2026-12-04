
using UnityEngine;

public class UnitAnimationController : MonoBehaviour
{
    [SerializeField] private Animator animator;

    private readonly int isMovingHash = Animator.StringToHash("IsMoving");
    private readonly int attackHash = Animator.StringToHash("Attack");
    private readonly int isDeadHash = Animator.StringToHash("IsDead");
    private readonly int directionXHash = Animator.StringToHash("DirectionX");
    private readonly int directionYHash = Animator.StringToHash("DirectionY");

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        if (animator == null)
        {
            Debug.LogError(name + ": No Animator found!");
            return;
        }

        Debug.Log(name + ": Animator Controller = " + animator.runtimeAnimatorController.name);
    }

    public void SetMoving(bool moving)
    {
        if (animator == null)
            return;

        animator.SetBool(isMovingHash, moving);
    }

    public void SetDirection(int x, int y)
    {
        if (animator == null)
            return;

        animator.SetFloat(directionXHash, x);
        animator.SetFloat(directionYHash, y);

        Debug.Log(
            name +
            " | Animator: " + animator.name +
            " | X: " + animator.GetFloat(directionXHash) +
            " | Y: " + animator.GetFloat(directionYHash)
        );
    }

    public void PlayAttack()
    {
        if (animator != null)
            animator.SetTrigger(attackHash);
    }

    public void PlayDeath()
    {
        if (animator != null)
            animator.SetBool(isDeadHash, true);
    }
}
