using System;
using System.Collections.Generic;
using System.Text.Json;
using KeyboardStreamDeck.Models;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Quản lý lịch sử Undo / Redo cho việc chỉnh sửa cấu hình phím KeyBindingV2.
    /// </summary>
    public class KeyBindingUndoManager
    {
        private readonly Stack<string> _undoStack = new();
        private readonly Stack<string> _redoStack = new();
        private string? _lastSnapshot;
        private bool _isUndoRedoInProgress;
        private const int MAX_UNDO_STEPS = 50;

        private static readonly JsonSerializerOptions UndoJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;
        public bool IsInProgress => _isUndoRedoInProgress;

        public void Reset(KeyBindingV2? initialBinding)
        {
            _undoStack.Clear();
            _redoStack.Clear();
            _lastSnapshot = initialBinding != null
                ? JsonSerializer.Serialize(initialBinding, UndoJsonOptions)
                : null;
        }

        public void Capture(KeyBindingV2? currentBinding)
        {
            if (_isUndoRedoInProgress || currentBinding == null) return;

            string current = JsonSerializer.Serialize(currentBinding, UndoJsonOptions);

            if (_lastSnapshot == null) { _lastSnapshot = current; return; }
            if (_lastSnapshot == current) return;

            _undoStack.Push(_lastSnapshot);
            _lastSnapshot = current;
            _redoStack.Clear();

            while (_undoStack.Count > MAX_UNDO_STEPS)
            {
                var trimmed = _undoStack.ToArray()[..MAX_UNDO_STEPS];
                _undoStack.Clear();
                for (int i = trimmed.Length - 1; i >= 0; i--) _undoStack.Push(trimmed[i]);
            }
        }

        public KeyBindingV2? Undo(KeyBindingV2? currentBinding)
        {
            if (_undoStack.Count == 0 || currentBinding == null) return null;

            string current = JsonSerializer.Serialize(currentBinding, UndoJsonOptions);
            _redoStack.Push(current);

            return Restore(_undoStack.Pop());
        }

        public KeyBindingV2? Redo(KeyBindingV2? currentBinding)
        {
            if (_redoStack.Count == 0 || currentBinding == null) return null;

            string current = JsonSerializer.Serialize(currentBinding, UndoJsonOptions);
            _undoStack.Push(current);

            return Restore(_redoStack.Pop());
        }

        private KeyBindingV2? Restore(string json)
        {
            var restored = JsonSerializer.Deserialize<KeyBindingV2>(json, UndoJsonOptions);
            if (restored == null) return null;

            _isUndoRedoInProgress = true;
            _lastSnapshot = json;
            return restored;
        }

        public void EndRestore()
        {
            _isUndoRedoInProgress = false;
        }
    }
}
