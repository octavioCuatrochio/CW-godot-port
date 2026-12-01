using System.Collections.Generic;

namespace Assets.Scripts.Game.Foundation;

internal class PersonalBankDiscount : Convertible
{
	private int _discountEnds;

	private int _discountValue;

	public bool DiscountExists => _discountEnds > HtmlLayer.serverUtc;

	public int DiscountEnds => _discountEnds;

	public int DiscountValue => _discountValue;

	public PersonalBankDiscount()
	{
		_discountEnds = HtmlLayer.serverUtc + SingletoneComponent<Globals>.Instance.GpDiscountTime * 3600;
		_discountValue = SingletoneComponent<Globals>.Instance.GpDiscount;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "discount_ends", ref _discountEnds, isWrite);
		JSON.ReadWrite(dict, "discount_value", ref _discountValue, isWrite);
	}

	public void CancelDiscount()
	{
		_discountEnds = 0;
		_discountValue = 0;
	}
}
