using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Building;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Interaction
{
    /// <summary>
    /// Tecla E: usa o que está na mira (pegar item, sacola...).
    /// O dono só procura o alvo e PEDE; o servidor confere a distância e executa.
    /// </summary>
    public sealed class PlayerInteractor : NetworkBehaviour
    {
        [Tooltip("Distância máxima (a partir dos olhos) para usar algo.")]
        [SerializeField] private float reach = 2.5f;
        [Tooltip("Folga que o servidor aceita (atraso de rede).")]
        [SerializeField] private float serverTolerance = 1.5f;

        /// <summary>Texto do que está na mira (null = nada). A HUD mostra.</summary>
        public string CurrentPrompt { get; private set; }

        private NetworkObject _target;
        private int _part;
        private PlayerMotor _motor;
        private PlayerVitals _vitals;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
        }

        private void Update()
        {
            if (!IsOwner)
                return;

            FindTarget();

            Keyboard kb = Keyboard.current;
            if (_target != null && kb != null && kb.eKey.wasPressedThisFrame)
                ServerInteract(_target, _part);
        }

        private void FindTarget()
        {
            _target = null;
            _part = 0;
            CurrentPrompt = null;

            Camera cam = Camera.main;
            bool blocked = cam == null || Cursor.lockState != CursorLockMode.Locked || (_vitals != null && _vitals.IsDead);
            if (blocked)
                return;

            _target = AimTarget(cam, out string prompt);
            CurrentPrompt = prompt;
        }

        /// <summary>O que dá para usar na mira desta câmera (null = nada) e o texto dele.</summary>
        public NetworkObject AimTarget(Camera cam, out string prompt)
        {
            prompt = null;
            Vector3 eye = transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);
            // Raio a partir da câmera (funciona em 1ª e 3ª pessoa); depois confere a distância a partir dos olhos.
            float camToEye = Vector3.Distance(cam.transform.position, eye);
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, reach + camToEye + 0.5f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform))
                    continue;

                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                PiecePart piece = interactable as PiecePart;
                if (interactable == null || (piece != null && piece.Prompt == null))
                {
                    // Bateu numa parede (sólida) antes de achar algo: para.
                    if (!hit.collider.isTrigger)
                        return null;
                    continue;
                }

                if (Vector3.Distance(eye, hit.point) > reach)
                    return null;

                NetworkObject target = hit.collider.GetComponentInParent<NetworkObject>();
                _part = piece != null ? piece.Key.Pack() : 0;
                prompt = target != null ? interactable.Prompt : null;
                return target;
            }
            return null;
        }

        [ServerRpc]
        private void ServerInteract(NetworkObject target, int part)
        {
            if (target == null || (_vitals != null && _vitals.IsDead))
                return;

            Vector3 eye = transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);
            if (target.TryGetComponent(out Building.Building building))
            {
                // Uma construção tem muitas peças: confere a distância da porta pedida.
                PieceKey door = PieceKey.Unpack(part);
                BuildingModel.LocalPose(door, 0, out Vector3 local, out _);
                if (Vector3.Distance(eye, building.transform.TransformPoint(local) + Vector3.up) <= reach + serverTolerance)
                    building.ServerToggleDoor(door, transform.position);
                return;
            }
            Collider col = target.GetComponentInChildren<Collider>();
            Vector3 closest = col != null ? col.ClosestPoint(eye) : target.transform.position;
            if (Vector3.Distance(eye, closest) > reach + serverTolerance)
                return;

            IInteractable interactable = target.GetComponent<IInteractable>();
            interactable?.ServerInteract(gameObject);
        }
    }
}
