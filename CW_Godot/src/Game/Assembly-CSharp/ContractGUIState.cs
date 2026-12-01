using System;

[Serializable]
internal class ContractGUIState
{
	public int iRewardCR;

	public int iRewardGP;

	public int iRewardSP;

	public ContractTaskType type;

	public int iContractNum;

	public int MaxProgress;

	public int currentProgress;

	public string description = string.Empty;

	public bool completed;

	public ContractGUIState()
	{
	}

	public ContractGUIState(int ID, int current, int maxCount, ContractTaskType type, ContractInfo contract)
	{
		description = contract.description;
		MaxProgress = maxCount;
		currentProgress = current;
		iContractNum = ID;
		iRewardCR = contract.prizeCR;
		iRewardGP = contract.prizeGP;
		iRewardSP = contract.prizeSP;
		this.type = type;
		completed = current == maxCount;
	}
}
