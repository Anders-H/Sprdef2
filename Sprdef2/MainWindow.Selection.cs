#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EditStateSprite;

namespace Sprdef2;

public partial class MainWindow
{
    private RadioButton _radioSelection = null!;
    private Label _selectionHelp = null!;
    private ToolStripMenuItem _copySelectionItem = null!;
    private ToolStripMenuItem _pasteSelectionItem = null!;
    private ToolStripMenuItem _deleteSelectionItem = null!;
    private ToolStripMenuItem _selectAllItem = null!;
    private ToolStripMenuItem _deselectItem = null!;
    private ToolStripMenuItem _confirmPasteItem = null!;
    private bool _clipboardHasSelection;

    private void InitializeSelectionCommands()
    {
        var icon = new Bitmap(16, 16);
        using (var graphics = Graphics.FromImage(icon))
        using (var pen = new Pen(Color.Black) { DashStyle = DashStyle.Dot })
            graphics.DrawRectangle(pen, 2, 3, 11, 9);
        Disposed += (_, _) => icon.Dispose();

        _radioSelection = new RadioButton
        {
            Name = "radioSelection", Text = "Select", Appearance = Appearance.Button,
            Location = new Point(4, 200), Size = new Size(100, 24), TabIndex = 7,
            Image = icon, ImageAlign = ContentAlignment.MiddleLeft,
            TextAlign = ContentAlignment.MiddleCenter, UseVisualStyleBackColor = true,
            AccessibleName = "Rectangle selection"
        };
        _radioSelection.CheckedChanged += (_, _) =>
        {
            if (_radioSelection.Checked && ActiveMdiChild is SpriteEditorWindow window)
                window.SetEditorTool(EditorToolEnum.Selection);
            UpdateSelectionCommands();
        };
        panel1.Controls.Add(_radioSelection);
        panel1.AutoScroll = true;
        _selectionHelp = new Label
        {
            Name = "selectionHelp", Location = new Point(4, 232), Size = new Size(100, 160),
            ForeColor = Color.White, Text = "Drag to select pixels.", Visible = false
        };
        panel1.Controls.Add(_selectionHelp);
        var tip = new ToolTip(components);
        tip.SetToolTip(_radioSelection, "Drag a rectangle, then Ctrl+C to copy. Ctrl+V to paste.");

        _copySelectionItem = SelectionMenuItem("&Copy", Keys.Control | Keys.C, (_, _) => CopySelectedPixels());
        _pasteSelectionItem = SelectionMenuItem("&Paste", Keys.Control | Keys.V, (_, _) => PasteSelectedPixels());
        _deleteSelectionItem = SelectionMenuItem("&Delete selection", Keys.Delete, (_, _) =>
            (ActiveMdiChild as SpriteEditorWindow)?.SelectionEditor.DeleteSelection());
        _selectAllItem = SelectionMenuItem("Select &all", Keys.Control | Keys.A, (_, _) => SelectAllPixels());
        _deselectItem = SelectionMenuItem("D&eselect / Cancel paste", Keys.Control | Keys.D, (_, _) =>
            (ActiveMdiChild as SpriteEditorWindow)?.SelectionEditor.Deselect());
        _confirmPasteItem = SelectionMenuItem("Confirm paste", Keys.None, (_, _) =>
            (ActiveMdiChild as SpriteEditorWindow)?.SelectionEditor.CommitPaste());
        _confirmPasteItem.ShortcutKeyDisplayString = "Enter";
        var items = new ToolStripItem[]
        {
            new ToolStripSeparator(), _copySelectionItem, _pasteSelectionItem, _deleteSelectionItem,
            _selectAllItem, _deselectItem, _confirmPasteItem
        };
        for (var i = 0; i < items.Length; i++)
            editToolStripMenuItem.DropDownItems.Insert(2 + i, items[i]);
        editToolStripMenuItem.DropDownOpening += (_, _) => UpdateSelectionCommands(true);
        MdiChildActivate += (_, _) => UpdateSelectionCommands(true);
        Activated += (_, _) => UpdateSelectionCommands(true);
        UpdateSelectionCommands(true);
    }

    private static ToolStripMenuItem SelectionMenuItem(string text, Keys shortcut, EventHandler handler)
    {
        var item = new ToolStripMenuItem(text) { ShortcutKeys = shortcut };
        item.Click += handler;
        return item;
    }

    internal void UpdateSelectionCommands(bool refreshClipboard = false)
    {
        if (_copySelectionItem == null) return;
        var editor = (ActiveMdiChild as SpriteEditorWindow)?.SelectionEditor;
        if (refreshClipboard)
            _clipboardHasSelection = ReadClipboardSelection() != null;
        _copySelectionItem.Enabled = _deleteSelectionItem.Enabled = editor?.HasSelection == true;
        _pasteSelectionItem.Enabled = editor != null && _clipboardHasSelection;
        _selectAllItem.Enabled = editor != null;
        _deselectItem.Enabled = editor != null && !editor.SelectionBounds.IsEmpty;
        _confirmPasteItem.Enabled = editor?.IsPasting == true;
        _selectionHelp.Visible = editor != null && _radioSelection.Checked;
        if (editor == null) return;
        _selectionHelp.Text = editor.IsPasting
            ? "Drag or use arrow keys to position.\n\nEnter: paste\nEsc: cancel\n\nPixels outside the sprite are clipped."
            : editor.IsMovingSelection
                ? "Move selection frame.\n\nEsc: restore position\n\nSprite pixels stay in place."
            : editor.HasSelection
                ? $"Selected: {editor.SelectionBounds.Width} x {editor.SelectionBounds.Height}\n\nDrag: move frame\nCtrl+C: copy\nCtrl+V: paste\nDelete: erase\nEsc: deselect"
                : "Drag to select pixels.\n\nCtrl+A: select all\nCtrl+V: paste";
    }

    private static SpriteSelectionData? ReadClipboardSelection()
    {
        try
        {
            var clipboard = Clipboard.GetDataObject();
            if (clipboard?.GetDataPresent(SpriteSelectionData.ClipboardFormat, false) == true &&
                SpriteSelectionData.TryFromClipboardText(clipboard.GetData(SpriteSelectionData.ClipboardFormat, false) as string, out var data))
                return data;
        }
        catch (ExternalException) { }
        return null;
    }

    private void CopySelectedPixels()
    {
        if (ActiveMdiChild is not SpriteEditorWindow window) return;
        var data = window.SelectionEditor.CopySelection();
        if (data == null) return;
        try
        {
            var clipboard = new DataObject();
            clipboard.SetData(SpriteSelectionData.ClipboardFormat, false, data.ToClipboardText());
            Clipboard.SetDataObject(clipboard, true);
            _clipboardHasSelection = true;
            UpdateSelectionCommands();
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "The clipboard is busy. Please try copying again.", "Copy", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        window.FocusEditor();
    }

    private void PasteSelectedPixels()
    {
        if (ActiveMdiChild is not SpriteEditorWindow window) return;
        var data = ReadClipboardSelection();
        if (data == null) return;
        if (data.MultiColor != window.Sprite.MultiColor)
        {
            MessageBox.Show(this, "Copy and paste currently require sprites with the same color mode.", "Paste", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _radioSelection.Checked = true;
        window.SelectionEditor.BeginPaste(data);
        UpdateSelectionCommands();
    }

    private void SelectAllPixels()
    {
        if (ActiveMdiChild is not SpriteEditorWindow window) return;
        _radioSelection.Checked = true;
        window.SelectionEditor.SelectAll();
        window.FocusEditor();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        return ProcessSelectionShortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);
    }

    internal bool ProcessSelectionShortcut(Keys keyData)
    {
        if (ActiveMdiChild is not SpriteEditorWindow window) return false;
        // Route from the MDI child as well, and read the clipboard at the time of paste.
        switch (keyData)
        {
            case Keys.Control | Keys.C: CopySelectedPixels(); return true;
            case Keys.Control | Keys.V: PasteSelectedPixels(); return true;
            case Keys.Control | Keys.A: SelectAllPixels(); return true;
            case Keys.Control | Keys.D: window.SelectionEditor.Deselect(); return true;
            case Keys.Delete when window.SelectionEditor.HasSelection:
                window.SelectionEditor.DeleteSelection(); return true;
        }
        return false;
    }
}
