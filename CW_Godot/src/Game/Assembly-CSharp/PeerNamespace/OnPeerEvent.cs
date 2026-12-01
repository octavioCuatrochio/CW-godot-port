namespace PeerNamespace;

internal interface OnPeerEvent
{
	void OnConnectionFailed();

	void OnConnectionSuccessful();

	void OnUpdateServersList();
}
