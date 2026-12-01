internal interface eObserved
{
	void OnNetworkEvent(eNetworkStream stream);

	UpdateType GetUpdateType();
}
