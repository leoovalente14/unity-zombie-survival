using UnityEngine;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Apresentação provisória do agachar: encolhe o boneco em altura (pivô nos pés).
    /// Quando o corpo tiver animações (Mixamo), isto vira um parâmetro do Animator.
    /// </summary>
    public sealed class PlayerBodyVisual : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [Tooltip("Raiz do boneco (CharacterVisual), com o pivô nos pés.")]
        [SerializeField] private Transform body;
        [SerializeField] private float smoothing = 12f;
        [Tooltip("Com modelo animado, quem agacha é a animação: aqui não encolhe.")]
        [SerializeField] private ZombieSurvival.Character.CharacterVisual characterVisual;

        private float _height;

        private void Start()
        {
            if (motor != null && motor.Settings != null)
                _height = MovementLogic.GetHeight(motor.State, motor.Settings);
        }

        private void LateUpdate()
        {
            if (motor == null || body == null || motor.Settings == null)
                return;

            float target = MovementLogic.GetHeight(motor.State, motor.Settings);
            _height = Mathf.Lerp(_height, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

            float ratio = _height / Mathf.Max(motor.Settings.standingHeight, 0.01f);
            if (characterVisual != null && characterVisual.Animator != null && characterVisual.Animator.runtimeAnimatorController != null)
                ratio = 1f;
            body.localPosition = Vector3.zero;
            body.localScale = new Vector3(1f, ratio, 1f);
        }
    }
}
