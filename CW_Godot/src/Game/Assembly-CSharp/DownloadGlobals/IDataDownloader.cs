namespace DownloadGlobals;

internal interface IDataDownloader
{
	bool IsDone { get; }

	bool IsSuccess { get; }

	bool IsError { get; }

	void Download();
}
