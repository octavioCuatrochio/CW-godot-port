internal interface eStruct<T> where T : struct
{
	void Clone(T i);

	void Clear();
}
