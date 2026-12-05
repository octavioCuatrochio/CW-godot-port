using System;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using G = Godot;

namespace CW.Port
{
	/// The Remastered server's welcome message (master server config.json welcomeLoginPopup, GET /v1/welcome): a banner at
	/// the top of the main menu once the player is logged in (the launcher hands over to the menu), for 30 seconds or until
	/// its X is clicked. Nothing when the server has no message (or doesn't answer).
	internal partial class WelcomeBanner : G.CanvasLayer
	{
		const double ShowSeconds = 30;
		static readonly G.Color Gold = new(0.95f, 0.66f, 0.22f);

		string m_Message;
		G.Control m_Panel;
		double m_Left = ShowSeconds;
		bool m_Closing;

		/// ask the master server at baseUrl (WebArchive.ServerBase) for its message; show it if there is one
		internal static void Fetch(G.Node parent, string baseUrl)
		{
			if (string.IsNullOrEmpty(baseUrl)) return;
			var task = Task.Run(() => Get(baseUrl + "/v1/welcome"));
			task.ContinueWith(t =>
			{
				if (t.Result is { Length: > 0 } msg && G.GodotObject.IsInstanceValid(parent))
					parent.CallDeferred(G.Node.MethodName.AddChild, new WelcomeBanner { m_Message = msg });
			});
		}

		static async Task<string> Get(string url)
		{
			try
			{
				using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
				using var res = await http.GetAsync(url);
				if (!res.IsSuccessStatusCode) return null;
				return (JsonNode.Parse(await res.Content.ReadAsStringAsync()) as JsonObject)?["message"]?.ToString()?.Trim();
			}
			catch (Exception e)
			{
				CW.Port.Log.Info("[welcome] " + e.Message);
				return null;
			}
		}

		public override void _Ready()
		{
			Layer = 190;   // above the game's GUI (100), under the launcher (200)
			var root = new G.Control { MouseFilter = G.Control.MouseFilterEnum.Ignore };
			root.SetAnchorsPreset(G.Control.LayoutPreset.FullRect);
			const string font = Launcher.AssetsDir + "fonts/DNC57_0.otf";
			if (G.ResourceLoader.Exists(font)) root.Theme = new G.Theme { DefaultFont = G.GD.Load<G.Font>(font) };
			AddChild(root);

			// a strip along the top: a thin gold rule under it, the message centred, the X at the right
			var panel = new G.PanelContainer { MouseFilter = G.Control.MouseFilterEnum.Stop };
			var box = new G.StyleBoxFlat { BgColor = new G.Color(0.04f, 0.045f, 0.055f, 0.94f), BorderColor = new G.Color(Gold.R, Gold.G, Gold.B, 0.75f), BorderWidthBottom = 2 };
			box.SetContentMarginAll(10);
			box.ContentMarginLeft = box.ContentMarginRight = 18;
			panel.AddThemeStyleboxOverride("panel", box);
			root.AddChild(panel);
			panel.SetAnchorsAndOffsetsPreset(G.Control.LayoutPreset.TopWide);

			var row = new G.HBoxContainer();
			row.AddThemeConstantOverride("separation", 14);
			panel.AddChild(row);
			row.AddChild(new G.Control { CustomMinimumSize = new G.Vector2(28, 0) });   // balances the X: the text stays centred
			var text = new G.Label
			{
				Text = m_Message, AutowrapMode = G.TextServer.AutowrapMode.WordSmart, HorizontalAlignment = G.HorizontalAlignment.Center,
				VerticalAlignment = G.VerticalAlignment.Center, SizeFlagsHorizontal = G.Control.SizeFlags.ExpandFill,
				AutoTranslateMode = G.Node.AutoTranslateModeEnum.Disabled,   // the server's own words
			};
			text.AddThemeFontSizeOverride("font_size", 17);
			text.AddThemeColorOverride("font_color", new G.Color(0.96f, 0.93f, 0.86f));
			row.AddChild(text);
			var close = new G.Button { Text = "✕", Flat = true, CustomMinimumSize = new G.Vector2(28, 28), SizeFlagsVertical = G.Control.SizeFlags.ShrinkCenter, TooltipText = "Close" };
			close.AddThemeFontSizeOverride("font_size", 18);
			close.AddThemeColorOverride("font_color", new G.Color(0.75f, 0.78f, 0.82f));
			close.AddThemeColorOverride("font_hover_color", Gold);
			close.AddThemeStyleboxOverride("focus", new G.StyleBoxEmpty());
			close.Pressed += Close;
			row.AddChild(close);

			m_Panel = panel;
			panel.Modulate = new G.Color(1, 1, 1, 0);
			CreateTween().TweenProperty(panel, "modulate:a", 1f, 0.5f);
			CW.Port.Log.Info("[welcome] showing the server's message");
		}

		public override void _Process(double delta)
		{
			if (m_Closing) return;
			m_Left -= delta;
			if (m_Left <= 0) Close();
		}

		void Close()
		{
			if (m_Closing) return;
			m_Closing = true;
			var tw = CreateTween();
			tw.TweenProperty(m_Panel, "modulate:a", 0f, 0.4f);
			tw.TweenCallback(G.Callable.From(QueueFree));
		}
	}
}
