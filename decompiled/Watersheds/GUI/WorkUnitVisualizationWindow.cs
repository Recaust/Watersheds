using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Watersheds.WorldGen;
using Watersheds.WorldGen.WatershedChunks;
using Watersheds.WorldGen.WatershedGenerationPipeline.WorkQueue;
using Timer = System.Windows.Forms.Timer;

namespace Watersheds.GUI;

public class WorkUnitVisualizationWindow : IDisposable
{
	private Form _form;

	private Panel _gridPanel;

	private Thread _windowThread;

	private Timer _refreshTimer;

	private volatile bool _isRunning;

	private volatile bool _disposed;

	private const int CELL_SIZE = 60;

	private const int GRID_WIDTH = 20;

	private const int GRID_HEIGHT = 14;

	private const int REFRESH_INTERVAL_MS = 500;

	private const float COLOR_BRIGHTNESS = 0.7f;

	private Point _viewportOffset = new Point(0, 0);

	private Point _dragStartMouse;

	private Point _dragStartViewport;

	private bool _isDragging;

	private float _zoomScale = 1f;

	private const float MIN_ZOOM = 0.25f;

	private const float MAX_ZOOM = 3f;

	private const float ZOOM_STEP = 0.15f;

	private WorkUnitVisualizationData _cachedData;

	private readonly object _dataLock = new object();

	private bool _hasAutocentered;

	private int EffectiveCellSize => (int)(60f * _zoomScale);

	public bool IsRunning => _isRunning;

	public void Open()
	{
		if (!_isRunning && !_disposed)
		{
			_windowThread = new Thread(RunWindow)
			{
				Name = "WorkUnitVisualizationThread",
				IsBackground = true
			};
			_windowThread.SetApartmentState(ApartmentState.STA);
			_windowThread.Start();
		}
	}

	private void RunWindow()
	{
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Expected Obj, but got Unknown
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Expected Obj, but got Unknown
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Expected Obj, but got Unknown
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Expected Obj, but got Unknown
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0100: Expected Obj, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0117: Expected Obj, but got Unknown
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Expected Obj, but got Unknown
		//IL_0151: Unknown result type (might be due to invalid IL or missing references)
		//IL_015b: Expected Obj, but got Unknown
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0171: Expected Obj, but got Unknown
		try
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			_form = new Form
			{
				Text = "Watershed Work Unit Visualization",
				ClientSize = new Size(1200, 840),
				StartPosition = (FormStartPosition)0,
				Location = new Point(100, 100),
				BackColor = Color.FromArgb(20, 20, 20),
				FormBorderStyle = (FormBorderStyle)4,
				MinimumSize = new Size(400, 300)
			};
			_gridPanel = new Panel
			{
				Dock = (DockStyle)5
			};
			typeof(Panel).InvokeMember("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.SetProperty, null, _gridPanel, new object[1] { true });
			((Control)_gridPanel).Paint += OnPaint;
			((Control)_gridPanel).MouseDown += OnMouseDown;
			((Control)_gridPanel).MouseMove += OnMouseMove;
			((Control)_gridPanel).MouseUp += OnMouseUp;
			((Control)_gridPanel).MouseWheel += OnMouseWheel;
			((Control)_form).Controls.Add((Control)(object)_gridPanel);
			_form.FormClosed += OnFormClosed;
			_refreshTimer = new Timer
			{
				Interval = 500
			};
			_refreshTimer.Tick += OnRefreshTick;
			_refreshTimer.Start();
			_isRunning = true;
			Application.Run(_form);
		}
		catch (Exception ex)
		{
			Console.WriteLine("WorkUnitVisualizationWindow error: " + ex.Message);
		}
		finally
		{
			Timer refreshTimer = _refreshTimer;
			if (refreshTimer != null)
			{
				refreshTimer.Stop();
			}
			((Component)(object)_refreshTimer)?.Dispose();
			_isRunning = false;
		}
	}

	private void OnRefreshTick(object sender, EventArgs e)
	{
		RefreshData();
		Panel gridPanel = _gridPanel;
		if (gridPanel != null)
		{
			((Control)gridPanel).Invalidate();
		}
	}

	private void RefreshData()
	{
		WatershedGeneration watershedGeneration = WatershedsMod.Instance?.watershedGeneration;
		if (watershedGeneration?.chunkStorage == null)
		{
			return;
		}
		WorkUnitVisualizationData workUnitVisualizationData = new WorkUnitVisualizationData();
		int effectiveCellSize = EffectiveCellSize;
		if (effectiveCellSize <= 0)
		{
			return;
		}
		int num = -_viewportOffset.X / effectiveCellSize;
		int num2 = -_viewportOffset.Y / effectiveCellSize;
		Panel gridPanel = _gridPanel;
		int num3 = ((gridPanel != null) ? ((Control)gridPanel).Width : 1200);
		Panel gridPanel2 = _gridPanel;
		int num4 = ((gridPanel2 != null) ? ((Control)gridPanel2).Height : 840);
		int num5 = num3 / effectiveCellSize + 2;
		int num6 = num4 / effectiveCellSize + 2;
		for (int i = -2; i <= num5 + 2; i++)
		{
			for (int j = -2; j <= num6 + 2; j++)
			{
				int num7 = num + i;
				int num8 = num2 + j;
				SmallWatershedChunk small = watershedGeneration.chunkStorage.GetSmall((X: num7, Z: num8));
				if (small != null)
				{
					workUnitVisualizationData.SetSmallChunkWorkUnit(num7, num8, small.CompletedWorkUnit);
				}
				int num9 = num7 / 2;
				int num10 = num8 / 2;
				if (!workUnitVisualizationData.HasLargeChunk(num9, num10))
				{
					LargeWatershedChunk large = watershedGeneration.chunkStorage.GetLarge((X: num9, Z: num10));
					if (large != null)
					{
						workUnitVisualizationData.SetLargeChunkWorkUnit(num9, num10, large.CompletedWorkUnit);
					}
				}
			}
		}
		lock (_dataLock)
		{
			_cachedData = workUnitVisualizationData;
		}
	}

	private void OnPaint(object sender, PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.None;
		graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		WorkUnitVisualizationData cachedData;
		lock (_dataLock)
		{
			cachedData = _cachedData;
		}
		if (cachedData == null)
		{
			using (Font font = new Font("Consolas", 12f))
			{
				using SolidBrush brush = new SolidBrush(Color.Gray);
				graphics.DrawString("Loading...", font, brush, 10f, 10f);
				return;
			}
		}
		int effectiveCellSize = EffectiveCellSize;
		if (effectiveCellSize <= 0)
		{
			return;
		}
		int num = -_viewportOffset.X / effectiveCellSize;
		int num2 = -_viewportOffset.Y / effectiveCellSize;
		int num3 = _viewportOffset.X % effectiveCellSize;
		int num4 = _viewportOffset.Y % effectiveCellSize;
		int num5 = ((Control)_gridPanel).Width / effectiveCellSize + 2;
		int num6 = ((Control)_gridPanel).Height / effectiveCellSize + 2;
		for (int i = 0; i <= num5; i++)
		{
			for (int j = 0; j <= num6; j++)
			{
				int num7 = num + i;
				int num8 = num2 + j;
				int displayWorkUnit = GetDisplayWorkUnit(cachedData, num7, num8);
				int x = i * effectiveCellSize + num3;
				int y = j * effectiveCellSize + num4;
				DrawCell(graphics, x, y, num7, num8, displayWorkUnit, effectiveCellSize);
			}
		}
	}

	private int GetDisplayWorkUnit(WorkUnitVisualizationData data, int smallX, int smallZ)
	{
		int smallChunkWorkUnit = data.GetSmallChunkWorkUnit(smallX, smallZ);
		if (smallChunkWorkUnit >= WorkUnitDefinitions.LARGE_SLOPE_SAMPLE && smallChunkWorkUnit <= WorkUnitDefinitions.LARGE_FINAL_PREPARATION)
		{
			int x = smallX / 2;
			int z = smallZ / 2;
			return data.GetLargeChunkWorkUnit(x, z);
		}
		return smallChunkWorkUnit;
	}

	private void DrawCell(Graphics g, int x, int y, int chunkX, int chunkZ, int workUnit, int cellSize)
	{
		Color colorForWorkUnit = GetColorForWorkUnit(workUnit);
		using (SolidBrush brush = new SolidBrush(colorForWorkUnit))
		{
			g.FillRectangle(brush, x, y, cellSize - 1, cellSize - 1);
		}
		using (Pen pen = new Pen(Color.FromArgb(60, 60, 60)))
		{
			g.DrawRectangle(pen, x, y, cellSize - 1, cellSize - 1);
		}
		float emSize = Math.Max(5f, 7f * _zoomScale);
		if (cellSize < 25)
		{
			return;
		}
		using Font font = new Font("Consolas", emSize);
		using SolidBrush brush2 = new SolidBrush(Color.White);
		string s = $"{chunkX}x";
		string s2 = $"{chunkZ}z";
		string s3 = ((workUnit >= 0) ? $"W{workUnit}" : "--");
		string stageAbbreviation = GetStageAbbreviation(workUnit);
		StringFormat format = new StringFormat
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Near
		};
		float num = (float)cellSize / 4.5f;
		float num2 = (float)cellSize * 0.07f;
		g.DrawString(s, font, brush2, x + cellSize / 2, (float)y + num2, format);
		g.DrawString(s2, font, brush2, x + cellSize / 2, (float)y + num2 + num, format);
		g.DrawString(s3, font, brush2, x + cellSize / 2, (float)y + num2 + num * 2f, format);
		g.DrawString(stageAbbreviation, font, brush2, x + cellSize / 2, (float)y + num2 + num * 3f, format);
	}

	private Color GetColorForWorkUnit(int workUnit)
	{
		if (workUnit < 0)
		{
			return ApplyBrightness(50, 50, 50);
		}
		var (workUnitStageType, iteration) = WorkUnitDefinitions.ParseWorkUnit(workUnit);
		return workUnitStageType switch
		{
			WorkUnitStageType.SmallSlopeSample => ApplyBrightness(100, 150, 255), 
			WorkUnitStageType.LargeSlopeSample => ApplyBrightness(255, 80, 80), 
			WorkUnitStageType.LargeDrainPressure => ApplyBrightness(255, 120, 80), 
			WorkUnitStageType.LargeWaterFlow => LerpColor(255, 140, 80, 255, 180, 80, iteration, WorkUnitDefinitions.FlowIterations), 
			WorkUnitStageType.LargeMainStreamPathing => LerpColor(255, 200, 80, 255, 220, 120, iteration, WorkUnitDefinitions.PathingIterations), 
			WorkUnitStageType.LargeMainStreamValidation => ApplyBrightness(255, 240, 150), 
			WorkUnitStageType.LargeFinalPreparation => ApplyBrightness(255, 255, 200), 
			WorkUnitStageType.SmallDrainPressure => ApplyBrightness(80, 200, 80), 
			WorkUnitStageType.SmallWaterFlow => LerpColor(80, 220, 120, 80, 240, 180, iteration, WorkUnitDefinitions.FlowIterations), 
			WorkUnitStageType.SmallMainStreamPathing => LerpColor(80, 255, 200, 100, 255, 255, iteration, WorkUnitDefinitions.PathingIterations), 
			WorkUnitStageType.SmallMainStreamValidation => ApplyBrightness(150, 255, 255), 
			WorkUnitStageType.SmallFinalPreparation => ApplyBrightness(220, 255, 220), 
			_ => ApplyBrightness(128, 128, 128), 
		};
	}

	private Color LerpColor(int r1, int g1, int b1, int r2, int g2, int b2, int iteration, int maxIterations)
	{
		if (maxIterations <= 1)
		{
			return ApplyBrightness(r1, g1, b1);
		}
		float num = (float)iteration / (float)(maxIterations - 1);
		int r3 = (int)((float)r1 + (float)(r2 - r1) * num);
		int g3 = (int)((float)g1 + (float)(g2 - g1) * num);
		int b3 = (int)((float)b1 + (float)(b2 - b1) * num);
		return ApplyBrightness(r3, g3, b3);
	}

	private Color ApplyBrightness(int r, int g, int b)
	{
		int red = Math.Clamp((int)((float)r * 0.7f), 0, 255);
		int green = Math.Clamp((int)((float)g * 0.7f), 0, 255);
		int blue = Math.Clamp((int)((float)b * 0.7f), 0, 255);
		return Color.FromArgb(red, green, blue);
	}

	private string GetStageAbbreviation(int workUnit)
	{
		if (workUnit < 0)
		{
			return "---";
		}
		return WorkUnitDefinitions.ParseWorkUnit(workUnit).stageType switch
		{
			WorkUnitStageType.SmallSlopeSample => "SSS", 
			WorkUnitStageType.LargeSlopeSample => "LSS", 
			WorkUnitStageType.LargeDrainPressure => "LDP", 
			WorkUnitStageType.LargeWaterFlow => "LWF", 
			WorkUnitStageType.LargeMainStreamPathing => "LMP", 
			WorkUnitStageType.LargeMainStreamValidation => "LMV", 
			WorkUnitStageType.LargeFinalPreparation => "LFP", 
			WorkUnitStageType.SmallDrainPressure => "SDP", 
			WorkUnitStageType.SmallWaterFlow => "SWF", 
			WorkUnitStageType.SmallMainStreamPathing => "SMP", 
			WorkUnitStageType.SmallMainStreamValidation => "SMV", 
			WorkUnitStageType.SmallFinalPreparation => "SFP", 
			_ => "???", 
		};
	}

	private void OnMouseDown(object sender, MouseEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Invalid comparison between Unknown and I4
		if ((int)e.Button == 1048576)
		{
			_isDragging = true;
			_dragStartMouse = e.Location;
			_dragStartViewport = _viewportOffset;
		}
	}

	private void OnMouseMove(object sender, MouseEventArgs e)
	{
		if (_isDragging)
		{
			int num = e.X - _dragStartMouse.X;
			int num2 = e.Y - _dragStartMouse.Y;
			_viewportOffset = new Point(_dragStartViewport.X + num, _dragStartViewport.Y + num2);
			((Control)_gridPanel).Invalidate();
		}
	}

	private void OnMouseUp(object sender, MouseEventArgs e)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Invalid comparison between Unknown and I4
		if ((int)e.Button == 1048576)
		{
			_isDragging = false;
		}
	}

	private void OnMouseWheel(object sender, MouseEventArgs e)
	{
		float zoomScale = _zoomScale;
		int effectiveCellSize = EffectiveCellSize;
		if (e.Delta > 0)
		{
			_zoomScale = Math.Min(3f, _zoomScale + 0.15f);
		}
		else
		{
			_zoomScale = Math.Max(0.25f, _zoomScale - 0.15f);
		}
		if (Math.Abs(zoomScale - _zoomScale) > 0.001f)
		{
			int effectiveCellSize2 = EffectiveCellSize;
			float num = (float)(e.X - _viewportOffset.X) / (float)effectiveCellSize;
			float num2 = (float)(e.Y - _viewportOffset.Y) / (float)effectiveCellSize;
			_viewportOffset = new Point((int)((float)e.X - num * (float)effectiveCellSize2), (int)((float)e.Y - num2 * (float)effectiveCellSize2));
			((Control)_gridPanel).Invalidate();
		}
	}

	private void OnFormClosed(object sender, FormClosedEventArgs e)
	{
		_isRunning = false;
	}

	public void CenterOnChunkThreadSafe(int chunkX, int chunkZ)
	{
		if (!_hasAutocentered)
		{
			_hasAutocentered = true;
			CenterOnChunk(chunkX, chunkZ);
		}
	}

	private void CenterOnChunk(int chunkX, int chunkZ)
	{
		int effectiveCellSize = EffectiveCellSize;
		int num = 10;
		int num2 = 7;
		_viewportOffset = new Point(-(chunkX - num) * effectiveCellSize, -(chunkZ - num2) * effectiveCellSize);
	}

	public void Close()
	{
		if (_form != null && ((Control)_form).IsHandleCreated && !((Control)_form).IsDisposed)
		{
			try
			{
				((Control)_form).Invoke((Action)_form.Close);
			}
			catch
			{
			}
		}
		if (_windowThread != null && _windowThread.IsAlive)
		{
			_windowThread.Join(2000);
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		Close();
		if (_refreshTimer != null)
		{
			_refreshTimer.Stop();
			((Component)(object)_refreshTimer).Dispose();
			_refreshTimer = null;
		}
		if (_form != null && !((Control)_form).IsDisposed)
		{
			try
			{
				((Component)(object)_form).Dispose();
			}
			catch
			{
			}
		}
		_form = null;
		_gridPanel = null;
	}
}
