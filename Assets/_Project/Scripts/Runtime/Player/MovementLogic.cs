using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// O que o jogador PEDE em um tick (vem do teclado/mouse/controle).
    /// O servidor recebe isso e decide o resultado.
    /// </summary>
    public struct MoveCommand
    {
        /// <summary>X = esquerda/direita, Y = frente/trás. Valores de -1 a 1.</summary>
        public Vector2 Move;
        public bool Run;
        public bool Jump;
        public bool Crouch;
        /// <summary>Para onde o jogador está olhando (graus, no eixo vertical).</summary>
        public float Yaw;
    }

    /// <summary>
    /// O estado do movimento que o servidor guarda e devolve ao cliente para correção.
    /// </summary>
    public struct MotorState
    {
        public Vector3 Velocity;
        public bool Grounded;
        public bool Crouching;
        /// <summary>Está correndo neste tick (quis correr E tinha stamina). Outros sistemas leem isto (ex.: fome cai mais rápido).</summary>
        public bool Running;
        public StaminaState Stamina;
    }

    /// <summary>
    /// Regras do movimento em C# puro: sem Unity Components, sem rede, sem câmera.
    /// Recebe estado + comando e devolve o novo estado e quanto o corpo deve andar.
    /// Por ser puro, roda igual no servidor e no cliente (necessário para a previsão de rede)
    /// e dá para testar sozinho.
    /// </summary>
    public static class MovementLogic
    {
        /// <summary>Pequena força para baixo que mantém o corpo "colado" no chão em rampas e degraus.</summary>
        private const float GroundStickVelocity = -2f;

        /// <summary>
        /// Calcula um passo da simulação.
        /// </summary>
        /// <param name="state">Estado atual (é atualizado).</param>
        /// <param name="cmd">O que o jogador pediu.</param>
        /// <param name="settings">Números do movimento.</param>
        /// <param name="stamina">Números da stamina (null = stamina infinita).</param>
        /// <param name="canStand">Se há espaço acima da cabeça para ficar de pé.</param>
        /// <param name="deltaTime">Duração do passo em segundos.</param>
        /// <returns>Deslocamento (metros) a aplicar no corpo neste passo.</returns>
        public static Vector3 Step(ref MotorState state, in MoveCommand cmd, MovementSettings settings, StaminaSettings stamina, bool canStand, float deltaTime)
        {
            return Step(ref state, cmd, settings, stamina, CarryModifiers.None, canStand, deltaTime);
        }

        /// <summary>Igual ao de cima, mas considerando o peso carregado (mais lento, gasta mais stamina, pode impedir correr/pular).</summary>
        public static Vector3 Step(ref MotorState state, in MoveCommand cmd, MovementSettings settings, StaminaSettings stamina, in CarryModifiers carry, bool canStand, float deltaTime)
        {
            // 1) Agachar: só levanta se tiver espaço acima da cabeça.
            if (cmd.Crouch)
                state.Crouching = true;
            else if (state.Crouching && canStand)
                state.Crouching = false;

            // 2) Direção desejada, relativa para onde o jogador olha.
            Vector2 input = Vector2.ClampMagnitude(cmd.Move, 1f);
            Quaternion facing = Quaternion.Euler(0f, cmd.Yaw, 0f);
            Vector3 wishDir = facing * new Vector3(input.x, 0f, input.y);

            // 3) Velocidade alvo: agachado < andando < correndo.
            //    Correr: só indo para frente, de pé e com stamina (exausto = anda).
            bool wantsRun = cmd.Run && input.y > 0.1f && !state.Crouching;
            state.Running = wantsRun && carry.CanRun && StaminaLogic.CanRun(state.Stamina, stamina);

            float speed;
            if (state.Crouching)
                speed = settings.crouchSpeed;
            else if (state.Running)
                speed = settings.runSpeed;
            else
                speed = settings.walkSpeed;
            speed *= carry.SpeedMultiplier;

            // 4) Acelera suavemente até a velocidade alvo (menos controle no ar).
            Vector3 horizontal = new Vector3(state.Velocity.x, 0f, state.Velocity.z);
            Vector3 target = wishDir * speed;
            float accel = state.Grounded ? settings.groundAcceleration : settings.airAcceleration;
            horizontal = Vector3.MoveTowards(horizontal, target, accel * deltaTime);

            // 5) Vertical: pulo e gravidade.
            float vertical = state.Velocity.y;
            if (state.Grounded && vertical < 0f)
                vertical = GroundStickVelocity;

            float jumpCost = stamina != null ? stamina.jumpCost * carry.StaminaCostMultiplier : 0f;
            if (state.Grounded && cmd.Jump && !state.Crouching && carry.CanJump
                && (stamina == null || state.Stamina.Current >= jumpCost))
            {
                StaminaLogic.Spend(ref state.Stamina, jumpCost, stamina);
                // v = raiz(2 * altura * gravidade) -> sobe exatamente jumpHeight metros.
                vertical = Mathf.Sqrt(2f * settings.jumpHeight * -settings.gravity);
                state.Grounded = false;
            }

            vertical += settings.gravity * deltaTime;
            if (vertical < -settings.maxFallSpeed)
                vertical = -settings.maxFallSpeed;

            // 6) Stamina: correndo gasta; senão recupera.
            StaminaLogic.Tick(ref state.Stamina, state.Running, stamina, deltaTime, carry.StaminaCostMultiplier);

            state.Velocity = new Vector3(horizontal.x, vertical, horizontal.z);
            return state.Velocity * deltaTime;
        }

        /// <summary>
        /// Atualiza o estado depois que o corpo se moveu e colidiu com o mundo.
        /// </summary>
        public static void AfterMove(ref MotorState state, bool grounded, bool hitCeiling)
        {
            state.Grounded = grounded;

            // Bateu a cabeça: para de subir.
            if (hitCeiling && state.Velocity.y > 0f)
                state.Velocity.y = 0f;
        }

        /// <summary>Altura do corpo para o estado atual.</summary>
        public static float GetHeight(in MotorState state, MovementSettings settings)
        {
            return state.Crouching ? settings.crouchingHeight : settings.standingHeight;
        }
    }
}
