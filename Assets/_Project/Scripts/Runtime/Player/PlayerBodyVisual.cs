using UnityEngine;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Apresentação provisória do corpo (cápsula): encolhe ao agachar.
    /// Quando entrar o modelo low poly com animações, este script é trocado por um que controla o Animator.
    /// </summary>
    public sealed class PlayerBodyVisual : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [Tooltip("A cápsula visual (filho do VisualRoot).")]
        [SerializeField] private Transform body;
        [SerializeField] private float smoothing = 12f;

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

            // A cápsula padrão do Unity tem 2 m de altura com o centro no meio.
            Vector3 scale = body.localScale;
            body.localScale = new Vector3(scale.x, _height * 0.5f, scale.z);
            body.localPosition = new Vector3(0f, _height * 0.5f, 0f);
        }
    }
}
