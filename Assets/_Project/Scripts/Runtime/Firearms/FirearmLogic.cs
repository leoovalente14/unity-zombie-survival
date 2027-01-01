using UnityEngine;

namespace ZombieSurvival.Firearms
{
    /// <summary>Contas do tiro em C# puro (sem rede nem tela), para testar fácil.</summary>
    public static class FirearmLogic
    {
        private const float AimedFraction = 0.4f;
        private const int ClimbShots = 6;

        /// <summary>Dano de uma bala: cheio de perto, diminui com a distância; na cabeça multiplica.</summary>
        public static float Damage(FirearmStats s, float distance, bool head)
        {
            float far = Mathf.InverseLerp(s.fullDamageRange, Mathf.Max(s.minDamageRange, s.fullDamageRange + 0.01f), distance);
            return s.damage * Mathf.Lerp(1f, s.minDamageFraction, far) * (head ? s.headshotMultiplier : 1f);
        }

        /// <summary>Meio-ângulo do cone de tiro, em graus.</summary>
        public static float Spread(FirearmStats s, float heat, bool aiming, bool moving, bool airborne)
        {
            float extra = heat + (moving ? s.movingSpread : 0f);
            return (aiming ? s.aimSpread + extra * AimedFraction : s.hipSpread + extra) + (airborne ? s.airborneSpread : 0f);
        }

        /// <summary>Desvia a direção dentro de um cone. u e v são sorteios de 0 a 1 (a raiz espalha por igual no círculo).</summary>
        public static Vector3 ApplySpread(Vector3 direction, float spreadDegrees, float u, float v)
        {
            float r = spreadDegrees * Mathf.Sqrt(u), a = v * Mathf.PI * 2f;
            return Quaternion.LookRotation(direction) * Quaternion.Euler(r * Mathf.Sin(a), r * Mathf.Cos(a), 0f) * Vector3.forward;
        }

        /// <summary>
        /// Recuo do tiro número "index" da rajada, em graus (x = para cima, y = para o lado).
        /// Sempre o mesmo desenho: sobe nos primeiros tiros, depois balança para os lados. Dá para aprender a segurar.
        /// </summary>
        public static Vector2 Recoil(FirearmStats s, int index, bool aiming)
        {
            float up = s.recoilUp * (index < ClimbShots ? 1f : 0.45f);
            float side = s.recoilSide * Mathf.Sin(index * 0.7f);
            return new Vector2(up, side) * (aiming ? s.aimRecoilMultiplier : 1f);
        }

        /// <summary>Puxar o mouse para baixo desconta primeiro do recuo; assim a mira não afunda quando o recuo volta.</summary>
        /// <param name="recoilUp">Recuo acumulado para cima, em graus.</param>
        /// <param name="lookDown">Movimento do mouse neste quadro, em graus (positivo = para baixo). Sai só o que sobrou.</param>
        public static void AbsorbRecoil(ref float recoilUp, ref float lookDown)
        {
            if (recoilUp <= 0f || lookDown <= 0f)
                return;
            float taken = Mathf.Min(recoilUp, lookDown);
            recoilUp -= taken;
            lookDown -= taken;
        }

        /// <summary>Com zoom, o mouse precisa girar menos para a mira andar igual na tela.</summary>
        public static float AimSensitivity(float fov, float normalFov) =>
            Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(normalFov * 0.5f * Mathf.Deg2Rad);
    }

    /// <summary>
    /// Relógio dos tiros do dono: agenda cada tiro em vez de contar "desde o último",
    /// assim a cadência é a mesma com 30 ou 144 quadros por segundo.
    /// </summary>
    public struct FireClock
    {
        /// <summary>Depois de uma travada do jogo, no máximo estes tiros saem juntos.</summary>
        public const int MaxShotsPerFrame = 3;

        private float _next;

        /// <returns>Quantos tiros saem neste quadro.</returns>
        public int Tick(float now, float interval, FireMode mode, bool pressed, bool held, int loaded)
        {
            if (loaded <= 0)
                return 0;
            if (mode == FireMode.Semi)
            {
                if (!pressed || now < _next)
                    return 0;
                _next = now + interval;
                return 1;
            }

            if (!held && !pressed)
                return 0;
            if (pressed || _next < now - interval * MaxShotsPerFrame)
                _next = Mathf.Max(_next, now); // parado: não acumula tiros
            int shots = 0;
            while (_next <= now && shots < loaded && shots < MaxShotsPerFrame)
            {
                shots++;
                _next += interval;
            }
            return shots;
        }
    }

    /// <summary>O servidor confere a cadência: aceita um pouco de atraso ou pressa da rede, mas não mais tiros que a arma dá.</summary>
    public struct FireRateGuard
    {
        private const float Tolerance = 0.25f;

        private float _next;

        public bool TryShoot(float now, float interval)
        {
            if (now < _next - Tolerance)
                return false;
            _next = Mathf.Max(_next, now) + interval;
            return true;
        }
    }

    /// <summary>Tiros seguidos: pioram o espalhamento e avançam o desenho do recuo; zera depois de uma pausa.</summary>
    public struct BurstTracker
    {
        private const float ResetSeconds = 0.35f;

        private float _heat;
        private float _last;
        private int _index;

        /// <summary>Espalhamento somado pelos tiros seguidos, em graus, neste momento.
        /// Dentro da rajada só sobe; recupera quando a pausa passa do intervalo normal entre tiros.</summary>
        public float Heat(float now, FirearmStats s) =>
            Mathf.Max(0f, _heat - Mathf.Max(0f, now - _last - s.ShotInterval * 1.5f) * s.spreadRecovery);

        public float SecondsSinceShot(float now) => now - _last;

        /// <summary>Registra um tiro. Devolve o número dele na rajada (0 = primeiro).</summary>
        public int Shoot(float now, FirearmStats s)
        {
            _heat = Mathf.Min(Heat(now, s) + s.spreadPerShot, s.maxSpreadFromShots);
            if (now - _last > ResetSeconds)
                _index = 0;
            _last = now;
            return _index++;
        }
    }
}
