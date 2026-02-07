using FastImageSift.Models;

namespace FastImageSift.Services;

public class DeleteHistoryService
{
    private readonly Stack<DeletedItem> _undoStack;
    private const int MaxUndoItems = 50;

    public DeleteHistoryService()
    {
        _undoStack = new Stack<DeletedItem>();
    }

    public bool CanUndo => _undoStack.Count > 0;

    public int UndoCount => _undoStack.Count;

    public void PushDelete(DeletedItem item)
    {
        _undoStack.Push(item);

        // Trim stack if too large
        if (_undoStack.Count > MaxUndoItems)
        {
            var items = _undoStack.ToArray();
            _undoStack.Clear();
            for (int i = MaxUndoItems - 1; i >= 0; i--)
            {
                _undoStack.Push(items[i]);
            }
        }
    }

    public DeletedItem? PopUndo()
    {
        if (_undoStack.Count == 0)
            return null;

        return _undoStack.Pop();
    }

    public void Clear()
    {
        _undoStack.Clear();
    }
}
