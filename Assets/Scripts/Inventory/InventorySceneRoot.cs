using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace TestApp2.Inventory
{
    public class InventorySceneRoot : MonoBehaviour
    {
        public static InventorySceneRoot Instance { get; private set; }

        [Header("Настройки")]
        [SerializeField] private int _unlockSlotPrice = 50;
        [SerializeField] private int _addCoinsAmount = 50;
        [SerializeField] private int _addAmmoPerType = 30;
        [SerializeField] private int _ammoStackMax = 50;
        [SerializeField] private Sprite[] _iconsByKind;

        private InventoryModel _model;
        private readonly List<InventorySlotUI> _slotUIs = new List<InventorySlotUI>();
        private Canvas _canvas;
        private Text _coinsText;
        private Text _weightText;
        private GameObject _popup;
        private Text _popupBody;
        private GameObject _dragIcon;
        private RectTransform _dragRect;
        private Image _dragImage;
        private int _dragFromIndex = -1;
        private bool _dragActive;

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;

            ItemCatalog.SetAmmoStackMax(_ammoStackMax);
            _model = new InventoryModel();
            _model.Changed += OnModelChanged;

            EnsureEventSystem();
            BuildUI();
            RefreshStats();
            RefreshAllSlots();
        }

        private void OnDestroy()
        {
            if (_model != null)
                _model.Changed -= OnModelChanged;
            if (Instance == this)
                Instance = null;
        }

        private void OnModelChanged()
        {
            RefreshStats();
            RefreshAllSlots();
        }

        private static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var root = new GameObject("Root");
            root.transform.SetParent(canvasGo.transform, false);
            var rootRt = root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

            var top = CreatePanel(root.transform, "Top", new Vector2(0, 0.5f), new Vector2(1, 1), new Color(0.15f, 0.15f, 0.18f));
            var topLayout = top.gameObject.AddComponent<VerticalLayoutGroup>();
            topLayout.padding = new RectOffset(24, 24, 24, 24);
            topLayout.spacing = 12;
            topLayout.childAlignment = TextAnchor.UpperCenter;
            topLayout.childControlWidth = true;
            topLayout.childControlHeight = false;
            topLayout.childForceExpandWidth = true;
            topLayout.childForceExpandHeight = false;

            AddButton(top, "Выстрелить", OnShoot);
            AddButton(top, "Добавить патроны", OnAddAmmo);
            AddButton(top, "Добавить предмет", OnAddItem);
            AddButton(top, "Удалить предмет", OnRemoveItem);
            AddButton(top, "Добавить монеты", OnAddCoins);

            var stats = new GameObject("Stats");
            stats.transform.SetParent(top, false);
            var statsRt = stats.AddComponent<RectTransform>();
            statsRt.sizeDelta = new Vector2(0, 80);
            var statsV = stats.AddComponent<VerticalLayoutGroup>();
            statsV.spacing = 6;
            statsV.childAlignment = TextAnchor.MiddleCenter;

            _coinsText = CreateText(stats.transform, "Монеты: 0", 28);
            _weightText = CreateText(stats.transform, "Вес: 0 кг", 28);

            var bottom = CreatePanel(root.transform, "Bottom", new Vector2(0, 0), new Vector2(1, 0.5f), new Color(0.12f, 0.12f, 0.14f));
            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(bottom, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0, 0);
            scrollRt.anchorMax = new Vector2(1, 1);
            scrollRt.offsetMin = new Vector2(16, 16);
            scrollRt.offsetMax = new Vector2(-16, -16);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewport.AddComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            viewport.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f);
            var mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            scroll.viewport = vpRt;

            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0, 1);
            contentRt.anchorMax = new Vector2(1, 1);
            contentRt.pivot = new Vector2(0.5f, 1);
            contentRt.anchoredPosition = Vector2.zero;

            var grid = content.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.cellSize = new Vector2(100, 100);
            grid.spacing = new Vector2(8, 8);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperCenter;
            scroll.content = contentRt;

            float rows = Mathf.Ceil(InventoryModel.SlotCount / 5f);
            contentRt.sizeDelta = new Vector2(0, rows * (100 + 8) + 16);

            for (int i = 0; i < InventoryModel.SlotCount; i++)
            {
                var slotGo = new GameObject($"Slot_{i}");
                slotGo.transform.SetParent(content.transform, false);
                var slotUi = slotGo.AddComponent<InventorySlotUI>();
                slotUi.Init(i, this, _model, _unlockSlotPrice);
                _slotUIs.Add(slotUi);
            }

            BuildPopup(root.transform);
            BuildDragIcon(canvasGo.transform);
        }

        private void BuildDragIcon(Transform parent)
        {
            _dragIcon = new GameObject("DragIcon");
            _dragIcon.transform.SetParent(parent, false);
            _dragRect = _dragIcon.AddComponent<RectTransform>();
            _dragRect.sizeDelta = new Vector2(80, 80);
            _dragImage = _dragIcon.AddComponent<Image>();
            _dragImage.raycastTarget = false;
            _dragIcon.SetActive(false);
        }

        private void BuildPopup(Transform parent)
        {
            _popup = new GameObject("ItemPopup");
            _popup.transform.SetParent(parent, false);
            var rt = _popup.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.1f, 0.25f);
            rt.anchorMax = new Vector2(0.9f, 0.75f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = _popup.AddComponent<Image>();
            img.color = new Color(0.2f, 0.22f, 0.28f, 0.98f);

            var layout = new GameObject("Layout");
            layout.transform.SetParent(_popup.transform, false);
            var lRt = layout.AddComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(24, 24);
            lRt.offsetMax = new Vector2(-24, -24);
            var v = layout.AddComponent<VerticalLayoutGroup>();
            v.spacing = 16;
            v.childAlignment = TextAnchor.UpperCenter;

            _popupBody = CreateText(layout.transform, "", 22);
            var le = _popupBody.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 200;
            le.flexibleHeight = 1;

            var closeGo = AddButton(layout.transform, "Закрыть", () => { _popup.SetActive(false); });
            closeGo.gameObject.GetComponent<LayoutElement>().preferredHeight = 64;
            _popup.SetActive(false);
        }

        public void ShowItemPopup(ItemKind kind, int count)
        {
            if (kind == ItemKind.None) return;
            _popupBody.text = InventoryModel.BuildItemDescription(kind, count);
            _popup.SetActive(true);
        }

        public Sprite GetIcon(ItemKind kind)
        {
            int idx = (int)kind - 1;
            if (_iconsByKind != null && idx >= 0 && idx < _iconsByKind.Length && _iconsByKind[idx] != null)
                return _iconsByKind[idx];
            return PlaceholderSprite(kind);
        }

        private static readonly Dictionary<ItemKind, Sprite> _placeholders = new Dictionary<ItemKind, Sprite>();

        private static Sprite PlaceholderSprite(ItemKind k)
        {
            if (_placeholders.TryGetValue(k, out var s) && s != null) return s;
            Color c = k switch
            {
                ItemKind.PistolAmmo => new Color(0.9f, 0.8f, 0.3f),
                ItemKind.RifleAmmo => new Color(0.7f, 0.5f, 0.2f),
                ItemKind.Pistol => new Color(0.5f, 0.5f, 0.55f),
                ItemKind.Rifle => new Color(0.4f, 0.45f, 0.4f),
                ItemKind.Jacket => new Color(0.3f, 0.45f, 0.7f),
                ItemKind.Vest => new Color(0.35f, 0.35f, 0.4f),
                ItemKind.Cap => new Color(0.8f, 0.3f, 0.3f),
                ItemKind.Helmet => new Color(0.55f, 0.55f, 0.6f),
                _ => Color.gray
            };
            var tex = new Texture2D(32, 32);
            for (int i = 0; i < 32 * 32; i++)
            {
                int x = i % 32, y = i / 32;
                bool edge = x < 2 || x > 29 || y < 2 || y > 29;
                tex.SetPixel(x, y, edge ? Color.black : c);
            }

            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f);
            _placeholders[k] = s;
            return s;
        }

        public void BeginDragFromSlot(int index, Sprite icon)
        {
            if (!_model.IsUnlocked(index)) return;
            var e = _model.GetSlot(index);
            if (e.IsEmpty) return;
            _dragFromIndex = index;
            _dragActive = true;
            _dragImage.sprite = icon;
            _dragIcon.transform.SetAsLastSibling();
            _dragIcon.SetActive(true);
        }

        public void DragAt(Vector2 screenPos)
        {
            if (!_dragActive) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvas.transform as RectTransform, screenPos, null, out var local);
            _dragRect.localPosition = local;
        }

        public void EndDrag(Vector2 screenPos)
        {
            if (!_dragActive)
            {
                _dragFromIndex = -1;
                return;
            }

            int target = RaycastSlotIndex(screenPos);
            if (target >= 0 && _dragFromIndex >= 0 &&
                _model.TryMoveOrMerge(_dragFromIndex, target, out var err))
            {
                if (!string.IsNullOrEmpty(err))
                    Debug.LogWarning(err);
            }

            _dragIcon.SetActive(false);
            _dragActive = false;
            _dragFromIndex = -1;
            RefreshAllSlots();
        }

        private int RaycastSlotIndex(Vector2 screenPos)
        {
            var results = new List<RaycastResult>();
            var data = new PointerEventData(EventSystem.current) { position = screenPos };
            EventSystem.current.RaycastAll(data, results);
            foreach (var r in results)
            {
                var slot = r.gameObject.GetComponentInParent<InventorySlotUI>();
                if (slot != null)
                    return slot.SlotIndex;
            }

            return -1;
        }

        private void RefreshStats()
        {
            _coinsText.text = $"Монеты: {_model.Coins}";
            _weightText.text = $"Общий вес инвентаря: {_model.TotalWeight():F2} кг";
        }

        private void RefreshAllSlots()
        {
            foreach (var s in _slotUIs)
                s.Refresh();
        }

        private void OnShoot()
        {
            if (_model.TryShoot(out var log, out var err))
                Debug.Log(log);
            else
                Debug.LogError(err);
            RefreshAllSlots();
        }

        private void OnAddAmmo()
        {
            if (_model.TryAddAmmoBothTypes(_addAmmoPerType, out var p, out var r, out var err))
            {
                Debug.Log("Патроны: " + p);
                Debug.Log("Патроны: " + r);
            }
            else
                Debug.LogError(err);
            RefreshAllSlots();
        }

        private void OnAddItem()
        {
            if (_model.TryAddRandomGear(out var kind, out var slot, out var err))
                Debug.Log(
                    $"Добавлен предмет «{ItemCatalog.GetDisplayName(kind)}» в слот #{slot}.");
            else
                Debug.LogError(err);
            RefreshAllSlots();
        }

        private void OnRemoveItem()
        {
            if (_model.TryRemoveRandomOccupied(out var kind, out var cnt, out var slot, out var err))
                Debug.Log(
                    $"Удалено из слота #{slot}: «{ItemCatalog.GetDisplayName(kind)}» x{cnt}.");
            else
                Debug.LogError(err);
            RefreshAllSlots();
        }

        private void OnAddCoins()
        {
            _model.AddCoins(_addCoinsAmount);
            Debug.Log($"Добавлено монет: {_addCoinsAmount}. Баланс: {_model.Coins}.");
            RefreshAllSlots();
        }

        public int UnlockPrice => _unlockSlotPrice;

        public void TryUnlockSlot(int index)
        {
            if (_model.TryUnlockSlot(index, _unlockSlotPrice, out var err))
                Debug.Log($"Слот #{index} разблокирован за {_unlockSlotPrice} монет.");
            else
                Debug.LogError(err);
            RefreshAllSlots();
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin,
            Vector2 anchorMax, Color? bg = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            if (bg.HasValue)
            {
                var i = go.AddComponent<Image>();
                i.color = bg.Value;
            }

            return rt;
        }

        private static RectTransform AddButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 56;
            le.minHeight = 48;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.28f, 0.5f, 0.85f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var text = CreateText(go.transform, label, 24);
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            return go.transform as RectTransform;
        }

        private static Text CreateText(Transform parent, string msg, int size)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = msg;
            t.fontSize = size;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(0, size + 8);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) t.font = font;
            return t;
        }
    }
}
