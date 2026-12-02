using System;
using G = Godot;

namespace CW.Port
{
	/// REWRITE.md (4 cores): Godot renders on its own thread (project.godot rendering/driver/threads/thread_model = 2,
	/// or `--render-thread separate`). Calls into the RenderingServer are then queued, and a queued texture upload keeps a
	/// reference to the Image it was given: the image must not change until the render thread has read it. The port keeps
	/// Images it changes again later (Texture2D.m_Image for SetPixel/Apply, the light table, the cookie atlas), so those
	/// uploads hand the server a snapshot. And Texture2D.GetImage on the editor build returns the very Image the texture was
	/// created from (the server's image cache): changing it in place (Decompress/Convert/Resize/FlipY) would change an
	/// upload still queued, so those reads are copied too.
	internal static class RenderThread
	{
		static int s_Separate = -1;
		internal static bool Separate
		{
			get
			{
				// asked on the main thread: false exactly when rendering runs on its own thread (whatever selected it)
				if (s_Separate < 0) s_Separate = G.RenderingServer.IsOnRenderThread() ? 0 : 1;
				return s_Separate == 1;
			}
		}
		/// the image to give a texture upload: a copy when rendering runs on its own thread
		internal static G.Image Snap(G.Image img) => img != null && Separate ? (G.Image)img.Duplicate() : img;
	}
}
