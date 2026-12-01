using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/SoundFactory")]
internal class SoundFactory : SingletoneForm<SoundFactory>
{
	public AudioClip[] knifeSounds;

	public AudioClip[] changeClips;

	public AudioClip[] fallPain;

	public AudioClip[] dieSounds;

	public AudioClip[] hitSounds;

	public AudioClip[] armorHitSounds;

	public AudioClip noAmmo;

	public AudioClip[] targetDestignation;

	public AudioClip[] mortarClips;

	public AudioClip[] explosionClips;

	public AudioClip[] whizClips;

	public AudioClipContainer[] groundShellHit;

	public PlacementClipContainer[] placementSounds;

	public AudioClip[] TeamElliminationSounds;

	public AudioClip[] chatRadio;

	public AudioClip[] TacticalConquestSounds;

	public AudioClip brokenLimb;

	public AudioClip SwitchOpticSound;

	public AudioClip AdditionalAmmunitionSound;

	public AudioClip ChangeWeaponSound;

	public AudioClip[] ReloadSound;

	public AudioClip[] CrouchSound;

	public AudioClip[] AimSound;

	public override void OnDisconnect()
	{
		SingletoneForm<SoundFactory>.instance = null;
	}
}
