internal class StandaloneLoginRequest : Login
{
	public const int WRONG_EMAIL_OR_PASS = 1001;

	public const int ATTEMPTS_LIMIT_EXCEEDED = 1006;

	public const int WRONG_HASH = 1007;

	public int Failresult;

	public int TimeLeft;

	public override void Initialize(params object[] args)
	{
		OnResponse(string.Empty);
	}
}
