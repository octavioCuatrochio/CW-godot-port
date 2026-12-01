namespace Friendster;

internal class AssetPost
{
	public string api_key = string.Empty;

	public string session_key = string.Empty;

	public string asset_serial = string.Empty;

	public byte[] bin = new byte[0];

	public int type;

	public float nonce;

	public string sig = string.Empty;

	public string format = string.Empty;
}
