using System;

internal class AATree<TKey, TValue> where TKey : IComparable<TKey>
{
	private class Node
	{
		internal int level;

		internal Node left;

		internal Node right;

		internal TKey key;

		internal TValue value;

		internal Node()
		{
			level = 0;
			left = this;
			right = this;
		}

		internal Node(TKey key, TValue value, Node sentinel)
		{
			level = 1;
			left = sentinel;
			right = sentinel;
			this.key = key;
			this.value = value;
		}
	}

	private Node root;

	private Node sentinel;

	private Node deleted;

	public TValue this[TKey key]
	{
		get
		{
			Node node = Search(root, key);
			return (node != null) ? node.value : default(TValue);
		}
		set
		{
			Node node = Search(root, key);
			if (node == null)
			{
				Add(key, value);
			}
			else
			{
				node.value = value;
			}
		}
	}

	public AATree()
	{
		root = (sentinel = new Node());
		deleted = null;
	}

	private void Skew(ref Node node)
	{
		if (node.level == node.left.level)
		{
			Node left = node.left;
			node.left = left.right;
			left.right = node;
			node = left;
		}
	}

	private void Split(ref Node node)
	{
		if (node.right.right.level == node.level)
		{
			Node right = node.right;
			node.right = right.left;
			right.left = node;
			node = right;
			node.level++;
		}
	}

	private bool Insert(ref Node node, TKey key, TValue value)
	{
		if (node == sentinel)
		{
			node = new Node(key, value, sentinel);
			return true;
		}
		int num = key.CompareTo(node.key);
		if (num < 0)
		{
			if (!Insert(ref node.left, key, value))
			{
				return false;
			}
		}
		else
		{
			if (num <= 0)
			{
				return false;
			}
			if (!Insert(ref node.right, key, value))
			{
				return false;
			}
		}
		Skew(ref node);
		Split(ref node);
		return true;
	}

	private bool Delete(ref Node node, TKey key)
	{
		if (node == sentinel)
		{
			return deleted != null;
		}
		int num = key.CompareTo(node.key);
		if (num < 0)
		{
			if (!Delete(ref node.left, key))
			{
				return false;
			}
		}
		else
		{
			if (num == 0)
			{
				deleted = node;
			}
			if (!Delete(ref node.right, key))
			{
				return false;
			}
		}
		if (deleted != null)
		{
			deleted.key = node.key;
			deleted.value = node.value;
			deleted = null;
			node = node.right;
		}
		else if (node.left.level < node.level - 1 || node.right.level < node.level - 1)
		{
			node.level--;
			if (node.right.level > node.level)
			{
				node.right.level = node.level;
			}
			Skew(ref node);
			Skew(ref node.right);
			Skew(ref node.right.right);
			Split(ref node);
			Split(ref node.right);
		}
		return true;
	}

	private Node Search(Node node, TKey key)
	{
		if (node == sentinel)
		{
			return null;
		}
		int num = key.CompareTo(node.key);
		if (num < 0)
		{
			return Search(node.left, key);
		}
		if (num > 0)
		{
			return Search(node.right, key);
		}
		return node;
	}

	public bool Add(TKey key, TValue value)
	{
		return Insert(ref root, key, value);
	}

	public bool Remove(TKey key)
	{
		return Delete(ref root, key);
	}
}
