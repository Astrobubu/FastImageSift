namespace FastImageSift.Models;

public enum PairedFileAction
{
    KeepBoth,
    KeepRawOnly,
    KeepJpegOnly
}

public class FinalizeOptions
{
    public string DestinationFolder { get; set; } = "Keepers";
    public PairedFileAction PairedAction { get; set; } = PairedFileAction.KeepBoth;
    public bool KeepUnpairedFiles { get; set; } = true;
}
