using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArknightsPlinko.UI
{
    public sealed partial class DebugControlBarUI
    {
        private GameObject _tuneRoot;
        private RectTransform _window, _grid;
        private TMP_Text _notice, _pageTitle, _pageHint, _slotText;
        private readonly List<Image> _nav = new List<Image>();
        private int _page, _slot = 1;
        private float _beforeEdit;
        private static readonly Color TextLight = new Color(.93f,.96f,1);
        private static readonly Color Subtle = new Color(.66f,.74f,.82f);
        private static readonly Color Cyan = new Color(.36f,.86f,1f);
        private static readonly Color Orange = new Color(1,.71f,.38f);
        private static readonly Color Control = new Color(.16f,.21f,.27f);
        private static readonly Color Plate = new Color(.095f,.131f,.17f);
        private static readonly Color Accent = new Color(.035f,.41f,.56f);

        private static RectTransform Box(Transform parent, string id, float x, float y, float w, float h, Color? tint = null)
        {
            var rect = (RectTransform)new GameObject(id, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(w,h);
            if (tint.HasValue) rect.gameObject.AddComponent<Image>().color = tint.Value;
            return rect;
        }

        private TMP_Text Label(Transform parent, string title, float x, float y, float w, float h,
            float size, Color color, bool center = false)
        {
            var rect = Box(parent, "Label", x,y,w,h);
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = _episode.captionText.font;
            t.text = title;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(size,16);
            t.fontSizeMax = size;
            t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            t.color = color;
            t.enableWordWrapping = false;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        private Button ActionButton(Transform parent, string title, float x,float y,float w,float h, Action action, Color? color = null)
        {
            var r = Box(parent,title,x,y,w,h,color ?? Control);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = r.GetComponent<Image>();
            b.onClick.AddListener(() => action());
            var c = b.colors;
            c.highlightedColor = new Color(.81f,.93f,1f);
            c.pressedColor = new Color(.67f,.8f,.9f);
            b.colors = c;
            Label(r,title,5,0,w-10,h,22,TextLight,true);
            return b;
        }

        public void OpenTuning()
        {
            if (controller == null || controller.Tuning == null || _tuneRoot != null) return;
            if (_episode == null) TogglePanel();
            var session = controller.Tuning;
            session.ReadCurrent();
            _beforeEdit = controller.CurrentSpeed;
            controller.SetTimeScale(0f);
            var root = Box(panelRoot.transform.parent, "MatchTuning", 0,0,0,0, new Color(.01f,.025f,.045f,.79f));
            _tuneRoot = root.gameObject;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            _window = Box(root,"Window",0,0,1512,902,new Color(.053f,.077f,.103f));
            _window.anchorMin = _window.anchorMax = _window.pivot = new Vector2(.5f,.5f);
            FitTuning();
            Box(_window,"Accent",0,0,1512,4,Cyan);
            Label(_window,"数值调整",25,12,250,54,34,TextLight);
            Label(_window,$"EP{controller.ActiveSetup.episodeNumber:00}    /    {controller.PlayingSetup.leftFaction.factionName}   VS   {controller.PlayingSetup.rightFaction.factionName}      ·      已暂停      ·      种子  {controller.CurrentSeed}",340,14,930,50,21,Subtle);
            ActionButton(_window,"关闭  Esc",1330,15,154,46,() => CloseTuning());
            Box(_window,"Rule",22,72,1468,1,Control);
            _nav.Clear();
            float height = Mathf.Min(46, 705f/session.Pages.Count);
            for (int i=0; i<session.Pages.Count; i++)
            {
                int index = i;
                var page = session.Pages[i];
                var btn = ActionButton(_window,page.Title,22,84+i*height,289,height-3,()=>ShowPage(index));
                var label = btn.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.margin = new Vector4(15,0,5,0);
                label.fontSizeMax = 20;
                _nav.Add(btn.image);
                Box(btn.transform,"Side",0,0,4,height-3,page.Side == 0 ? Orange : page.Side == 1 ? Cyan : Subtle);
            }
            _pageTitle = Label(_window,"",340,86,1100,54,31,TextLight);
            _pageHint = Label(_window,"",342,135,1135,38,20,Subtle);
            _notice = Label(_window,"",342,740,1140,42,21,Cyan);
            ActionButton(_window,"恢复默认",22,810,137,60,()=>{session.ResetDraft(); Redraw("已填入开局默认值，点应用后生效");});
            ActionButton(_window,"撤销",169,810,141,60,()=>{
                if (session.Undo(out string err)) Redraw("已撤销"); else Note(err,true);
            });
            var slot = ActionButton(_window,"预设 1",340,810,126,60,()=>{ _slot = _slot%3+1; _slotText.text = "预设 "+_slot; Note("当前选择本机预设 "+_slot); });
            _slotText = slot.GetComponentInChildren<TMP_Text>();
            _slotText.text = "预设 "+_slot;
            ActionButton(_window,"读取",474,810,122,60,()=>{
                if (session.Load(_slot,out string err)) Redraw("已读取预设 "+_slot+"，点应用后生效"); else Note(err,true);
            });
            ActionButton(_window,"应用并保存",606,810,195,60,()=>{
                if(session.Save(_slot,out string err)) Redraw("已应用并保存至本机预设 "+_slot); else Note(err,true);
            });
            ActionButton(_window,"应用并同种子重开",848,810,296,60,()=>{
                if (!session.Apply(out string err)) { Note(err,true); return; }
                CloseTuning(false);
                controller.Replay(true);
                panelRoot.SetActive(false);
            });
            ActionButton(_window,"应用到当前局",1157,810,325,60,()=>{
                if (session.Apply(out string err)) Redraw("已应用到当前局，关闭面板继续战斗"); else Note(err,true);
            },Accent);
            ShowPage(Mathf.Clamp(_page,0,session.Pages.Count-1));
        }

        private void FitTuning()
        {
            var rect = ((RectTransform)_tuneRoot.transform).rect;
            _window.localScale = Vector3.one * Mathf.Max(.01f, Mathf.Min(rect.width/1570f,rect.height/950f));
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_tuneRoot != null && _window != null) FitTuning();
        }

        private void CloseTuning(bool resume = true)
        {
            if (_tuneRoot == null) return;
            _tuneRoot.SetActive(false);
            Destroy(_tuneRoot);
            _tuneRoot = null;
            _window = _grid = null;
            _nav.Clear();
            if (resume && controller != null)
            {
                controller.SetTimeScale(_beforeEdit);
                UpdateSpeedHighlights(_beforeEdit);
            }
        }
        private void Note(string text, bool warning = false)
        {
            _notice.color = warning ? Orange : Cyan;
            _notice.text = text;
        }
        private void Redraw(string text)
        {
            ShowPage(_page);
            Note(text);
        }

        private void ShowPage(int index)
        {
            var page = controller.Tuning.Pages[index];
            _page = index;
            for (int i=0; i<_nav.Count; i++) _nav[i].color = index==i ? Accent : Plate;
            _pageTitle.text = page.Title;
            _pageHint.text = page.Hint ?? "输入数值或点击加减按钮。调整生命上限时按比例保留血量，已发射的弹道不变。";
            Note("修改仅影响本局。点击预设编号可切换三个本地存档位。关闭将放弃未应用的输入。");
            if (_grid != null) { _grid.gameObject.SetActive(false); Destroy(_grid.gameObject); }
            _grid = Box(_window,"Values",340,184,1144,552);
            for (int i=0; i<page.Fields.Count; i++)
                FieldRow(page.Fields[i],(i%2)*578,(i/2)*79);
        }

        private void FieldRow(MatchTuning.Field f, float x, float y)
        {
            var row = Box(_grid,f.Label,x,y,566,71,Plate);
            Label(row,f.Label,16,5,243,35,22,TextLight);
            Label(row,"默认  "+MatchTuning.Field.Format(f.Original),17,37,243,28,17,Subtle);
            var holder = Box(row,"Value",335,10,151,51,new Color(.033f,.051f,.073f));
            var field = holder.gameObject.AddComponent<TMP_InputField>();
            var txt = Label(holder,"",6,0,139,51,24,TextLight,true);
            txt.enableAutoSizing = false;
            txt.richText = false;
            txt.overflowMode = TextOverflowModes.Masking;
            field.textViewport = holder;
            field.textComponent = txt;
            field.targetGraphic = holder.GetComponent<Image>();
            field.characterLimit = 12;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.contentType = f.Integer ? TMP_InputField.ContentType.IntegerNumber : TMP_InputField.ContentType.DecimalNumber;
            field.onValueChanged.AddListener(value=>{
                f.Draft = value;
                txt.color = !f.Parse(out float n) ? Orange : Mathf.Approximately(n,f.Value) ? TextLight : Cyan;
            });
            field.text = f.Draft;
            void Adjust(int direction)
            {
                if (!f.Parse(out float n)) n = f.Value;
                n = Mathf.Clamp((float)Math.Round(n + f.Step * direction, 5),f.Min,f.Max);
                field.text = MatchTuning.Field.Format(n);
            }
            ActionButton(row,"-",270,10,55,51,()=>Adjust(-1));
            ActionButton(row,"+",496,10,55,51,()=>Adjust(1));
        }
    }
}
