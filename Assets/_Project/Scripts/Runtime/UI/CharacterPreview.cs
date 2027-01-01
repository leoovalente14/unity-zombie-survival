using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Character;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Mostra o personagem do jogador, em 3D e animado, dentro de uma imagem da tela.
    /// É uma cópia só visual do boneco, longe do mapa, com câmera e luzes próprias (não escurece à noite).
    /// </summary>
    public sealed class CharacterPreview : MonoBehaviour
    {
        /// <summary>Camada (layer) só do boneco da tela, para as luzes do mapa não mexerem nele.</summary>
        private const int PreviewLayer = 31;
        private static readonly Vector3 StagePosition = new Vector3(0f, -500f, 0f);

        private RawImage _image;
        private RenderTexture _texture;
        private GameObject _stage;
        private Transform _turntable;
        private CharacterVisual _visual;
        private Camera _camera;
        private float _yaw = DefaultYaw;

        private const float DefaultYaw = 160f; // quase de frente para a câmera

        public void Setup(RawImage image)
        {
            _image = image;
            _image.enabled = false;
        }

        /// <summary>Gira o boneco (arrastar o mouse em cima dele).</summary>
        public void Rotate(float degrees)
        {
            _yaw += degrees;
            if (_turntable != null)
                _turntable.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        public void Show(PlayerInventory player)
        {
            PlayerAppearance appearance = player != null ? player.GetComponent<PlayerAppearance>() : null;
            if (appearance == null || appearance.Visual == null)
            {
                Hide();
                return;
            }

            if (_stage == null)
                BuildStage();
            IsolateLights();
            _stage.SetActive(true);
            _yaw = DefaultYaw;
            Rotate(0f);

            _visual.SetCatalog(appearance.Visual.Catalog);
            _visual.Apply(appearance.Appearance);
            SetLayer(_visual.transform);
            Frame(appearance);

            _image.texture = _texture;
            _image.enabled = true;
        }

        public void Hide()
        {
            if (_stage != null)
                _stage.SetActive(false);
            if (_image != null)
                _image.enabled = false;
        }

        private void OnDestroy()
        {
            if (_camera != null)
                _camera.targetTexture = null;
            if (_stage != null)
                Destroy(_stage);
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }

        private void BuildStage()
        {
            Vector2 size = _image.rectTransform.rect.size;
            // O dobro do tamanho na tela, para o contorno ficar liso.
            _texture = new RenderTexture(Mathf.RoundToInt(size.x * 2f), Mathf.RoundToInt(size.y * 2f), 24, RenderTextureFormat.ARGB32) { name = "RT_Personagem" };

            _stage = new GameObject("Palco_Personagem") { hideFlags = HideFlags.DontSave };
            _stage.transform.position = StagePosition;

            _turntable = new GameObject("Giro").transform;
            _turntable.SetParent(_stage.transform, false);
            _visual = _turntable.gameObject.AddComponent<CharacterVisual>();

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.transform.SetParent(_stage.transform, false);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f); // fundo vazio: o painel aparece atrás
            _camera.allowHDR = false; // com HDR a transparência do fundo se perde
            _camera.cullingMask = 1 << PreviewLayer;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 20f;
            _camera.fieldOfView = 18f;
            _camera.targetTexture = _texture;

            AddLight("Luz_Principal", new Vector3(-1.8f, 2.6f, -2.6f), new Color(1f, 0.94f, 0.84f), 5f);
            AddLight("Luz_Lateral", new Vector3(2.4f, 1.4f, -1.6f), new Color(0.75f, 0.85f, 1f), 1.6f);
        }

        private void AddLight(string lightName, Vector3 pos, Color color, float intensity)
        {
            Light l = new GameObject(lightName).AddComponent<Light>();
            l.transform.SetParent(_stage.transform, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.range = 12f;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PreviewLayer;
        }

        /// <summary>Afasta a câmera o suficiente para o corpo inteiro caber.</summary>
        private void Frame(PlayerAppearance appearance)
        {
            AppearanceCatalog.Character def = _visual.Catalog != null ? _visual.Catalog.Get(appearance.Appearance.character) : null;
            float height = def != null ? def.height : 1.8f;
            float distance = height * 1.12f * 0.5f / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _camera.transform.localPosition = new Vector3(0f, height * 0.5f, -distance);
            _camera.transform.localRotation = Quaternion.identity;
        }

        private static void SetLayer(Transform t)
        {
            t.gameObject.layer = PreviewLayer;
            for (int i = 0; i < t.childCount; i++)
                SetLayer(t.GetChild(i));
        }

        /// <summary>Sol, lua e câmera do jogo ignoram o boneco da tela.</summary>
        private static void IsolateLights()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                    l.cullingMask &= ~(1 << PreviewLayer);
            }
            if (Camera.main != null)
                Camera.main.cullingMask &= ~(1 << PreviewLayer);
        }
    }
}
