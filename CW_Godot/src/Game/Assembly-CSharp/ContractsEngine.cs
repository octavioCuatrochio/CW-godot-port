using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class ContractsEngine
{
	public static void DisarmExplode(ServerNetPlayer player, Maps map, BeaconAction action)
	{
		List<ContractInfo> list = new List<ContractInfo>();
		list.Add(player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex]);
		list.Add(player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex]);
		list.Add(player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex]);
		for (int i = 0; i < 3; i++)
		{
			ContractInfo contractInfo = list[i];
			if ((contractInfo.task_type != ContractType.Disarm || action != BeaconAction.disarm) && (contractInfo.task_type != ContractType.Explode || action != BeaconAction.explode))
			{
				continue;
			}
			try
			{
				if (player.UserInfo.contractsInfo.getCurrentCount(i) < contractInfo.task_counter && contractInfo.DisarmExplode(map))
				{
					IncreaseContractCounter(contractInfo, player);
				}
			}
			catch (Exception e)
			{
				Console.exception(e);
				break;
			}
		}
	}

	public static void Kill(ServerNetPlayer player, ServerNetPlayer target, AchievementTarget achivTarget, AchievementKillType killType, KillStreakEnum difficult, WeaponNature weaponNature, Maps map, GameMode mode, bool farmDetected = false)
	{
		if (farmDetected || (Peer.HardcoreMode && player.IsTeam(target)))
		{
			return;
		}
		List<ContractInfo> list = new List<ContractInfo>();
		list.Add(player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex]);
		list.Add(player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex]);
		list.Add(player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex]);
		for (int i = 0; i < 3; i++)
		{
			ContractInfo contractInfo = list[i];
			if (contractInfo.task_type != ContractType.Kill)
			{
				continue;
			}
			try
			{
				if (player.UserInfo.contractsInfo.getCurrentCount(i) < contractInfo.task_counter && contractInfo.Kill(weaponNature, player, target, achivTarget, killType, difficult, map, mode, target.Level, target.UserInfo.playerClass))
				{
					IncreaseContractCounter(contractInfo, player);
				}
			}
			catch (Exception e)
			{
				Console.exception(e);
				break;
			}
		}
	}

	public static void MatchResult(ServerNetPlayer player, GameMode mode, MatchResultInfo matchResult, Maps map)
	{
		List<ContractInfo> list = new List<ContractInfo>();
		list.Add(player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex]);
		list.Add(player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex]);
		list.Add(player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex]);
		for (int i = 0; i < 3; i++)
		{
			ContractInfo contractInfo = list[i];
			if (contractInfo.task_type == ContractType.WinMatch && player.UserInfo.contractsInfo.getCurrentCount(i) < contractInfo.task_counter && contractInfo.MatchResult(player, mode, matchResult, map))
			{
				IncreaseContractCounter(contractInfo, player, contractInfo.task_type == ContractType.ExpMatch || contractInfo.task_type == ContractType.EarnExp, contractInfo.task_type == ContractType.ExpMatch);
			}
		}
	}

	public static void ClearPointsAtEarnExpMatch(ServerNetPlayer player)
	{
		try
		{
			if (!(player == null))
			{
				if (player.UserInfo.contractsInfo.easy.Length > player.UserInfo.contractsInfo.CurrentEasyIndex && player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_counter > player.UserInfo.contractsInfo.CurrentEasyCount)
				{
					player.UserInfo.contractsInfo.CurrentEasyCount = 0;
				}
				if (player.UserInfo.contractsInfo.normal.Length > player.UserInfo.contractsInfo.CurrentNormalIndex && player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex].task_counter > player.UserInfo.contractsInfo.CurrentNormalCount)
				{
					player.UserInfo.contractsInfo.CurrentNormalCount = 0;
				}
				if (player.UserInfo.contractsInfo.hard.Length > player.UserInfo.contractsInfo.CurrentHardIndex && player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_counter > player.UserInfo.contractsInfo.CurrentHardCount)
				{
					player.UserInfo.contractsInfo.CurrentHardCount = 0;
				}
			}
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public static void OnEarnExpShowAtMatchEnd(ServerNetPlayer player)
	{
		if (player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_counter > player.UserInfo.contractsInfo.CurrentEasyCount)
		{
			player.RaiseContract(ContractTaskType.EasyTask, player.UserInfo.contractsInfo.CurrentEasyCount);
		}
		if (player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex].task_counter > player.UserInfo.contractsInfo.CurrentNormalCount)
		{
			player.RaiseContract(ContractTaskType.NormalTask, player.UserInfo.contractsInfo.CurrentNormalCount);
		}
		if (player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_type == ContractType.ExpMatch && player.UserInfo.contractsInfo.Hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_counter > player.UserInfo.contractsInfo.CurrentHardCount)
		{
			player.RaiseContract(ContractTaskType.HardTask, player.UserInfo.contractsInfo.CurrentHardCount);
		}
	}

	public static void OnEarnExp(ServerNetPlayer player, GameMode mode, int perKillExp, int obtainedExp, Maps map)
	{
		if (perKillExp > 0)
		{
			if (!Peer.HardcoreMode && player.UserInfo.skillsInfos[139].Unlocked)
			{
				perKillExp *= 2;
				obtainedExp *= 2;
			}
			RiseOnEarnExp(player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex], player, mode, perKillExp, obtainedExp, map);
			RiseOnEarnExp(player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex], player, mode, perKillExp, obtainedExp, map);
			RiseOnEarnExp(player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex], player, mode, perKillExp, obtainedExp, map);
		}
	}

	private static void RiseOnEarnExp(ContractInfo contractInfo, ServerNetPlayer player, GameMode mode, int perKillExp, int obtainedExp, Maps map)
	{
		if ((contractInfo.game_mode != mode && contractInfo.game_mode != GameMode.any) || (contractInfo.task_type != ContractType.EarnExp && contractInfo.task_type != ContractType.ExpMatch) || (map != contractInfo.MAP && contractInfo.MAP != Maps.none) || (contractInfo.MAP != Maps.none && contractInfo.MAP != Maps.all && map != contractInfo.MAP))
		{
			return;
		}
		int num = 0;
		if (contractInfo.DIFFCLTY == ContractTaskType.EasyTask)
		{
			if (contractInfo.task_counter == player.UserInfo.contractsInfo.CurrentEasyCount)
			{
				return;
			}
			if (contractInfo.task_type != ContractType.ExpMatch)
			{
				num = player.UserInfo.contractsInfo.CurrentEasyCount;
				player.UserInfo.contractsInfo.CurrentEasyCount += perKillExp;
			}
			else
			{
				player.UserInfo.contractsInfo.CurrentEasyCount = 0;
			}
		}
		if (contractInfo.DIFFCLTY == ContractTaskType.NormalTask)
		{
			if (contractInfo.task_counter == player.UserInfo.contractsInfo.CurrentNormalCount)
			{
				return;
			}
			if (contractInfo.task_type != ContractType.ExpMatch)
			{
				num = player.UserInfo.contractsInfo.CurrentNormalCount;
				player.UserInfo.contractsInfo.CurrentNormalCount += perKillExp;
			}
			else
			{
				player.UserInfo.contractsInfo.CurrentNormalCount = 0;
			}
		}
		if (contractInfo.DIFFCLTY == ContractTaskType.HardTask)
		{
			if (contractInfo.task_counter == player.UserInfo.contractsInfo.CurrentHardCount)
			{
				return;
			}
			if (contractInfo.task_type != ContractType.ExpMatch)
			{
				num = player.UserInfo.contractsInfo.CurrentHardCount;
				player.UserInfo.contractsInfo.CurrentHardCount += perKillExp;
			}
			else
			{
				player.UserInfo.contractsInfo.CurrentHardCount = 0;
			}
		}
		num += ((contractInfo.task_type == ContractType.ExpMatch) ? obtainedExp : perKillExp);
		if (num >= contractInfo.task_counter)
		{
			num = contractInfo.task_counter;
			if (contractInfo.DIFFCLTY == ContractTaskType.EasyTask)
			{
				player.UserInfo.contractsInfo.CurrentEasyCount = contractInfo.task_counter;
			}
			if (contractInfo.DIFFCLTY == ContractTaskType.NormalTask)
			{
				player.UserInfo.contractsInfo.CurrentNormalCount = contractInfo.task_counter;
			}
			if (contractInfo.DIFFCLTY == ContractTaskType.HardTask)
			{
				player.UserInfo.contractsInfo.CurrentHardCount = contractInfo.task_counter;
			}
		}
		if ((perKillExp > 0 || obtainedExp > 0) && contractInfo.task_counter >= num)
		{
			player.RaiseContract(contractInfo.DIFFCLTY, num);
		}
	}

	private static void IncreaseContractCounter(ContractInfo contract, ServerNetPlayer player, bool useXP = false, bool matchOnly = false)
	{
		int num = 1;
		if (useXP)
		{
			num = player.Points;
		}
		if (!Peer.HardcoreMode && player.UserInfo.skillsInfos[139].Unlocked)
		{
			num *= 2;
		}
		if (contract.DIFFCLTY == ContractTaskType.EasyTask)
		{
			int num2 = Mathf.Min(player.UserInfo.contractsInfo.easyCounter + num, player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_counter);
			player.UserInfo.contractsInfo.easyCounter = num2;
			if (!matchOnly)
			{
				player.RaiseContract(ContractTaskType.EasyTask, num2);
			}
			else if (num2 == player.UserInfo.contractsInfo.easy[player.UserInfo.contractsInfo.CurrentEasyIndex].task_counter)
			{
				player.RaiseContract(ContractTaskType.EasyTask, num2);
			}
		}
		else if (contract.DIFFCLTY == ContractTaskType.NormalTask)
		{
			int num3 = Mathf.Min(player.UserInfo.contractsInfo.normalCounter + num, player.UserInfo.contractsInfo.CurrentNormal.task_counter);
			player.UserInfo.contractsInfo.normalCounter = num3;
			if (!matchOnly)
			{
				player.RaiseContract(ContractTaskType.NormalTask, num3);
			}
			else if (num3 == player.UserInfo.contractsInfo.normal[player.UserInfo.contractsInfo.CurrentNormalIndex].task_counter)
			{
				player.RaiseContract(ContractTaskType.NormalTask, num3);
			}
		}
		else if (contract.DIFFCLTY == ContractTaskType.HardTask)
		{
			int num4 = Mathf.Min(player.UserInfo.contractsInfo.hardCounter + num, player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_counter);
			player.UserInfo.contractsInfo.hardCounter = num4;
			if (!matchOnly)
			{
				player.RaiseContract(ContractTaskType.HardTask, num4);
			}
			else if (num4 == player.UserInfo.contractsInfo.hard[player.UserInfo.contractsInfo.CurrentHardIndex].task_counter)
			{
				player.RaiseContract(ContractTaskType.HardTask, num4);
			}
		}
	}
}
