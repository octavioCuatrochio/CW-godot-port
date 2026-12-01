using CW.Port;
using CW.UI;

internal class CWGUI : MonoBehaviour, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private static UiContent tmpContent = new UiContent();

	private static CWGUI pointer = null;

	public UiStyle spawnChooseButton = new UiStyle();

	public UiStyle spawnChooseButtonPushed = new UiStyle();

	public UiStyle blackBackText = new UiStyle();

	public UiStyle menuButton = new UiStyle();

	public UiStyle rifleButton = new UiStyle();

	public UiStyle spawnMapBackGround = new UiStyle();

	public UiStyle standartWhiteKorataki = new UiStyle();

	public UiStyle emptyStile = new UiStyle();

	public UiStyle startButton = new UiStyle();

	public UiStyle fullscreenButton = new UiStyle();

	public UiStyle mainMenuButton = new UiStyle();

	public UiStyle secondaryWeaponButton = new UiStyle();

	public UiStyle primaryWeaponButton = new UiStyle();

	public UiStyle weaponSetButton = new UiStyle();

	public UiStyle weaponKitButton = new UiStyle();

	public UiStyle saveWeaponKitButon = new UiStyle();

	public UiStyle renameWeaponKitButton = new UiStyle();

	public UiStyle wtaskButton = new UiStyle();

	public UiStyle wtaskActiveSecondaryButton = new UiStyle();

	public UiStyle wtaskActivePrimaryButton = new UiStyle();

	public UiStyle playerInfoButton = new UiStyle();

	public UiStyle addBalanceButton = new UiStyle();

	public UiStyle friendInviteButton = new UiStyle();

	public UiStyle repairButton = new UiStyle();

	public UiStyle checkboxButton = new UiStyle();

	public UiStyle yesnoButton = new UiStyle();

	public UiStyle closeButton = new UiStyle();

	public UiStyle closeButtonSmall = new UiStyle();

	public UiStyle findGamesMainButton = new UiStyle();

	public UiStyle findGamesCheckboxButton = new UiStyle();

	public UiStyle findGamesRefreshButton = new UiStyle();

	public UiStyle findGamesConnectButton = new UiStyle();

	public UiStyle careerMainButton = new UiStyle();

	public UiStyle careerSkillsMainButton = new UiStyle();

	public UiStyle careerSkillsButton = new UiStyle();

	public UiStyle careerSkillsAddBalanceButton = new UiStyle();

	public UiStyle careerSkillsResetButton = new UiStyle();

	public UiStyle careerSkillsUnlockButton = new UiStyle();

	public UiStyle careerSummaryButton = new UiStyle();

	public UiStyle careerRatingClansButton = new UiStyle();

	public UiStyle careerRatingSmallButton = new UiStyle();

	public UiStyle careerRatingVotesButton = new UiStyle();

	public UiStyle bankMainButton = new UiStyle();

	public UiStyle bankBuyButton = new UiStyle();

	public UiStyle awardsStyle = new UiStyle();

	public UiStyle healthStyle = new UiStyle();

	public UiStyle standartDNC5714 = new UiStyle();

	public UiStyle standartKorataki18 = new UiStyle();

	public UiStyle standartTahoma9 = new UiStyle();

	public UiStyle smallCheckBox = new UiStyle();

	public UiStyle hardcoreCheckBox = new UiStyle();

	public UiStyle friendsCheckBox = new UiStyle();

	public UiStyle EmptyButton = new UiStyle();

	public UiStyle FavoriteButton = new UiStyle();

	public UiStyle NotFavoriteButton = new UiStyle();

	public Texture2D FavoriteIcon;

	public Texture2D black;

	public UiStyle MastCharacteristicStyle = new UiStyle();

	public UiStyle MastWindowHeaderStyle = new UiStyle();

	public UiStyle MastUnlockedMetaLevelIndexStyle = new UiStyle();

	public UiStyle MastLockedMetaLevelIndexStyle = new UiStyle();

	public UiStyle MastProgressBarLabelStyle = new UiStyle();

	public UiStyle MastModDescHeaderStyle = new UiStyle();

	public UiStyle MastModDescContentStyle = new UiStyle();

	public UiStyle MastCurrentModsHeaderStyle = new UiStyle();

	public UiStyle MastCurrentModsNameStyle = new UiStyle();

	public UiStyle MastCurrentModsNotAllowedStyle = new UiStyle();

	public UiStyle MastCharactPosStyle = new UiStyle();

	public UiStyle MastCharactNegStyle = new UiStyle();

	public UiStyle MastCharactOldStyle = new UiStyle();

	public UiStyle MastCharactNewStyle = new UiStyle();

	public UiStyle MastMPCountStyle = new UiStyle();

	public UiStyle MastExpCountStyle = new UiStyle();

	public UiStyle MastMPPriceStyle = new UiStyle();

	public UiStyle MastWTaskProgressStyle = new UiStyle();

	public UiStyle MastUnlockBtnStyle = new UiStyle();

	public UiStyle MastEquipModBtnStyle = new UiStyle();

	public UiStyle MastViewerBtnStyle = new UiStyle();

	public UiStyle MastViewerZoomInBtnStyle = new UiStyle();

	public UiStyle MastViewerZoomOutBtnStyle = new UiStyle();

	public UiStyle MastModBtnStyle = new UiStyle();

	public UiStyle MastSaveBtnStyle = new UiStyle();

	public UiStyle MastFillUpBalanceBtnStyle = new UiStyle();

	public UiStyle MastWtaskBtnStyle = new UiStyle();

	public static CWGUI p => pointer;

	public static float CalcCentredOffset(float width1, float width2)
	{
		return Godot.Mathf.Abs((width1 - width2) / 2f);
	}

	private void Start()
	{
		if (pointer == null)
		{
			pointer = this;
		}
	}

	public static void RotateGUI(float angle, Vector2 center)
	{
		if (angle == 0f)
		{
			ui.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one);
		}
		else
		{
			ui.GuiRotateAroundPivot(angle, center);
		}
	}

	public static void PictureCentered(Vector2 pos, Texture2D picture, Vector2 scale)
	{
		ui.DrawTexture(new Rect(pos.x - (float)picture.width * scale.x / 2f, pos.y - (float)picture.height * scale.y / 2f, (float)picture.width * scale.x, (float)picture.height * scale.y), picture, ScaleMode.ScaleToFit, alphaBlend: true);
	}

	public static bool Button(Rect position, UiContent content, UiStyle style)
	{
		if (ui.Button(position, content, style))
		{
			Audio.Play(Vector3.zero, MainGUI.Instance.clickSoundPrefab, -1f, -1f);
			return true;
		}
		return false;
	}

	public static bool Button(Rect position, string text, UiStyle style)
	{
		tmpContent.text = text;
		if (ui.Button(position, tmpContent, style))
		{
			Audio.Play(Vector3.zero, MainGUI.Instance.clickSoundPrefab, -1f, -1f);
			return true;
		}
		return false;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
	}
}
