using System;
using gameManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Ui
{
    public class DialogUI : MonoBehaviour
    {
        private VisualElement _root;
        private VisualElement _activeOverlay;

        public void Initialize(VisualElement root)
        {
            _root = root;
        }

      
        public void ShowMessage(string title, string message, string primaryBtnText, Action onPrimaryClick, string secondaryBtnText = null, Action onSecondaryClick = null, VisualElement body = null)
        {
            CloseDialog(); 

            var overlay = new VisualElement();
            overlay.AddToClassList("dialog-overlay");

            var box = new VisualElement();
            box.AddToClassList("dialog-box");

           
            if (!string.IsNullOrEmpty(title))
            {
                var titleLabel = new Label(title);
                titleLabel.AddToClassList("dialog-title");
                box.Add(titleLabel);
            }

          
            if (!string.IsNullOrEmpty(message))
            {
                var msgLabel = new Label(message);
                msgLabel.AddToClassList("dialog-message");
                box.Add(msgLabel);
            }

        
            if (body != null) box.Add(body);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("dialog-button-row");

          
            // primaryBtnText null ise düğme yok: seçim body içindeki düğmelerle yapılır
            if (!string.IsNullOrEmpty(primaryBtnText))
            {
                var btnPrimary = new Button(() => { Sfx.Menu(); CloseDialog(); onPrimaryClick?.Invoke(); }) { text = primaryBtnText };
                btnPrimary.AddToClassList("dialog-btn");
                btnPrimary.AddToClassList("dialog-btn--primary");
                btnRow.Add(btnPrimary);
            }

            // İkinci Buton (varsa)
            if (!string.IsNullOrEmpty(secondaryBtnText))
            {
                var btnSecondary = new Button(() => { Sfx.Menu(); CloseDialog(); onSecondaryClick?.Invoke(); }) { text = secondaryBtnText };
                btnSecondary.AddToClassList("dialog-btn");
                btnSecondary.AddToClassList("dialog-btn--no"); 
                btnRow.Add(btnSecondary);
            }

            box.Add(btnRow);
            overlay.Add(box);

            _root.Add(overlay);
            _activeOverlay = overlay;
        }

        public void CloseDialog()
        {
            if (_activeOverlay != null && _root.Contains(_activeOverlay))
            {
                _root.Remove(_activeOverlay);
                _activeOverlay = null;
            }
        }
    }
}