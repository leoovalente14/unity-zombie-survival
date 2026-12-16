using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Player;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// Aparência do jogador na rede.
    /// - O dono manda a aparência que escolheu na tela de criação (AppearanceStore) ao entrar.
    /// - O servidor confere (Sanitized: nada fora da lista) e guarda numa SyncVar (um int).
    /// - Todo mundo que vê este jogador, inclusive quem entra depois, monta o boneco com o CharacterVisual.
    /// </summary>
    public sealed class PlayerAppearance : NetworkBehaviour
    {
        [SerializeField] private CharacterVisual visual;
        [Tooltip("Não aceita trocar de aparência mais rápido que isso (evita spam de pedidos).")]
        [SerializeField] private float minSecondsBetweenChanges = 0.5f;

        private readonly SyncVar<int> _packed = new SyncVar<int>(-1);
        private float _lastChangeTime = -999f;

        public CharacterAppearance Appearance =>
            CharacterAppearance.TryUnpack(_packed.Value, out CharacterAppearance a) ? a : CharacterAppearance.Default;

        public CharacterVisual Visual => visual;

        private void Awake()
        {
            _packed.OnChange += OnPackedChanged;
            if (visual != null)
                visual.Rebuilt += OnVisualRebuilt;
        }

        private void OnDestroy()
        {
            _packed.OnChange -= OnPackedChanged;
            if (visual != null)
                visual.Rebuilt -= OnVisualRebuilt;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            // Mostra algo na hora (a aparência que já veio da rede, ou a padrão enquanto o dono não manda a dele).
            ApplyVisual(Appearance);

            if (IsOwner)
                ServerSetAppearance(AppearanceStore.Current.Pack());
        }

        /// <summary>(Dono) troca a aparência em jogo. Por enquanto só a tela de criação muda, mas fica pronto.</summary>
        public void RequestChange(CharacterAppearance appearance)
        {
            if (IsOwner)
                ServerSetAppearance(appearance.Pack());
        }

        [ServerRpc]
        private void ServerSetAppearance(int packed)
        {
            if (Time.unscaledTime - _lastChangeTime < minSecondsBetweenChanges && _packed.Value >= 0)
                return;
            if (!CharacterAppearance.TryUnpack(packed, out CharacterAppearance appearance))
                return;
            _lastChangeTime = Time.unscaledTime;
            _packed.Value = appearance.Pack(); // re-empacota já corrigido
        }

        private void OnPackedChanged(int previous, int next, bool asServer)
        {
            // No host o OnChange pode chegar duas vezes (servidor e cliente): o Apply só troca o que mudou.
            if (!IsClientStarted)
                return; // servidor dedicado não precisa de boneco
            if (CharacterAppearance.TryUnpack(next, out CharacterAppearance a))
                ApplyVisual(a);
        }

        private void ApplyVisual(CharacterAppearance appearance)
        {
            if (visual != null)
                visual.Apply(appearance);
        }

        private void OnVisualRebuilt()
        {
            // Em 1ª pessoa a câmera esconde o corpo; peças novas precisam entrar nessa regra.
            if (IsOwner && PlayerCameraRig.Instance != null)
                PlayerCameraRig.Instance.RefreshBody(transform);
        }
    }
}
