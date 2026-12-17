namespace Suwstocks.Server.Research;

internal sealed record Shown(string MediaType, byte[] Bytes)
{
    public bool Pdf => MediaType == "application/pdf";

    public string Base64 => Convert.ToBase64String(Bytes);
}
