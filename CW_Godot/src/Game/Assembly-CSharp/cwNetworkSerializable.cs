internal interface cwNetworkSerializable
{
	void Serialize(eNetworkStream stream);

	void Deserialize(eNetworkStream stream);
}
