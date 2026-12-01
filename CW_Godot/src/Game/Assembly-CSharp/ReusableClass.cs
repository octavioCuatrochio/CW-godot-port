internal interface ReusableClass<T> where T : class, new()
{
	void Clear();

	void Clone(T i);
}
