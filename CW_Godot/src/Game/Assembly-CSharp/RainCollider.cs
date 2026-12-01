using System;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(Collider))]
[ExecuteInEditMode]
[RequireComponent(typeof(Rigidbody))]
public class RainCollider : MonoBehaviour
{
	public event Action OnEnter;

	public event Action OnExit;

	private void OnTriggerEnter(Collider other)
	{
		if (OnEnter != null)
		{
			OnEnter();
		}
	}

	private void OnTriggerExit(Collider other)
	{
		if (OnExit != null)
		{
			OnExit();
		}
	}
}
