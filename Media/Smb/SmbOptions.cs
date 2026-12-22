namespace dpOnDotnet.Media.Smb;

public sealed class SmbOptions
{
    public string Server { get; set; } = "";
    public string Share { get; set; } = "";
    public string Path { get; set; } = "";
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string Domain { get; set; } = "";
}
