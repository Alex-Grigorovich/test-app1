using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TestApp2.Inventory
{
    [RequireComponent(typeof(Image))]
    public class InventorySlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler
    {
        public int SlotIndex { get; private set; }

        private InventoryModel _model;
        private InventorySceneRoot _root;
        private int _unlockPrice;
        private Image _bg;
        private Image _icon;
        private Text _count;
        private GameObject _lockPanel;
        private Text _lockHint;
        private Vector2 _pressPos;
        private bool _movedEnough;
        private bool _suppressNextClick;

        public void Init(int index, InventorySceneRoot root, InventoryModel model, int unlockPrice)
        {
            SlotIndex = index;
            _root = root;
            _model = model;
            _unlockPrice = unlockPrice;

            var rt = GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(100, 100);

            _bg = GetComponent<Image>();
            _bg.color = new Color(0.25f, 0.25f, 0.3f);
            _bg.raycastTarget = true;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(transform, false);
            _icon = iconGo.AddComponent<Image>();
            _icon.raycastTarget = false;
            var iconRt = _icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.1f, 0.1f);
            iconRt.anchorMax = new Vector2(0.9f, 0.85f);
            iconRt.offsetMin = iconRt.offsetMax = Vector2.zero;

            var countGo = new GameObject("Count");
            countGo.transform.SetParent(transform, false);
            _count = countGo.AddComponent<Text>();
            _count.fontSize = 20;
            _count.color = Color.white;
            _count.alignment = TextAnchor.LowerRight;
            _count.raycastTarget = false;
            var countRt = _count.rectTransform;
            countRt.anchorMin = new Vector2(0.5f, 0);
            countRt.anchorMax = new Vector2(1, 0.35f);
            countRt.offsetMin = new Vector2(0, 2);
            countRt.offsetMax = new Vector2(-4, 0);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) _count.font = font;

            _lockPanel = new GameObject("Lock");
            _lockPanel.transform.SetParent(transform, false);
            var lockImg = _lockPanel.AddComponent<Image>();
            lockImg.color = new Color(0, 0, 0, 0.75f);
            lockImg.raycastTarget = true;
            var lockRt = _lockPanel.GetComponent<RectTransform>();
            lockRt.anchorMin = Vector2.zero;
            lockRt.anchorMax = Vector2.one;
            lockRt.offsetMin = lockRt.offsetMax = Vector2.zero;

            var hintGo = new GameObject("Hint");
            hintGo.transform.SetParent(_lockPanel.transform, false);
            _lockHint = hintGo.AddComponent<Text>();
            _lockHint.fontSize = 14;
            _lockHint.color = Color.yellow;
            _lockHint.alignment = TextAnchor.MiddleCenter;
            _lockHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lockHint.verticalOverflow = VerticalWrapMode.Overflow;
            if (font != null) _lockHint.font = font;
            var hintRt = _lockHint.rectTransform;
            hintRt.anchorMin = Vector2.zero;
            hintRt.anchorMax = Vector2.one;
            hintRt.offsetMin = new Vector2(4, 4);
            hintRt.offsetMax = new Vector2(-4, -4);
        }

        public void Refresh()
        {
            bool unlocked = _model.IsUnlocked(SlotIndex);
            var e = _model.GetSlot(SlotIndex);
            _lockPanel.SetActive(!unlocked);
            if (!unlocked)
            {
                _lockHint.text = $"Нажми\n{_unlockPrice} монет";
                _icon.enabled = false;
                _count.text = "";
                return;
            }

            if (e.IsEmpty)
            {
                _icon.enabled = false;
                _count.text = "";
            }
            else
            {
                _icon.enabled = true;
                _icon.sprite = _root.GetIcon(e.Kind);
                _icon.preserveAspect = true;
                if (ItemCatalog.IsAmmo(e.Kind) && e.Count > 1)
                    _count.text = e.Count.ToString();
                else
                    _count.text = "";
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_suppressNextClick)
            {
                _suppressNextClick = false;
                return;
            }

            if (!_model.IsUnlocked(SlotIndex))
            {
                _root.TryUnlockSlot(SlotIndex);
                return;
            }

            var s = _model.GetSlot(SlotIndex);
            if (!s.IsEmpty)
                _root.ShowItemPopup(s.Kind, s.Count);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _movedEnough = false;
            _pressPos = eventData.position;
            if (!_model.IsUnlocked(SlotIndex)) return;
            var s = _model.GetSlot(SlotIndex);
            if (s.IsEmpty) return;
            _root.BeginDragFromSlot(SlotIndex, _root.GetIcon(s.Kind));
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Vector2.Distance(eventData.position, _pressPos) > 10f)
                _movedEnough = true;
            _root.DragAt(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _root.EndDrag(eventData.position);
            if (_movedEnough)
                _suppressNextClick = true;
            _movedEnough = false;
        }
    }
}
