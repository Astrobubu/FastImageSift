namespace FastImageSift.Models;

public class DeletedItem
{
    public ImagePair Pair { get; }
    public int OriginalIndex { get; }
    public List<string> DeletedPaths { get; }

    public DeletedItem(ImagePair pair, int originalIndex, List<string> deletedPaths)
    {
        Pair = pair;
        OriginalIndex = originalIndex;
        DeletedPaths = deletedPaths;
    }
}
