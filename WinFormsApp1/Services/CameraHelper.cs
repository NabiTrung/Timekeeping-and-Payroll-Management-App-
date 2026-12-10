using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
#if USE_OPENCV
using OpenCvSharp;
using OpenCvSharp.Extensions;
#endif

namespace QuanLyChamCong.Services
{
    public sealed class CameraDeviceInfo
    {
        public int Index { get; init; }
        public string Name { get; init; } = string.Empty;

        public override string ToString() => Name;
    }

    public sealed class CapturedImageResult
    {
        public string RelativePath { get; init; } = string.Empty;
        public string FullPath { get; init; } = string.Empty;
        public string Base64String { get; init; } = string.Empty;
        public DateTime CapturedAt { get; init; }
    }

    public sealed class CameraHelper : IDisposable
    {
#if USE_OPENCV
        private readonly object _syncLock = new();
        private CancellationTokenSource? _cts;
        private Task? _captureTask;
        private PictureBox? _previewBox;
        private Mat? _latestFrame;
        private int _uiUpdatePending;
        private volatile bool _isRunning;
#endif
        private bool _disposed;

#if USE_OPENCV
        public bool IsRunning => _isRunning;
#else
        public bool IsRunning => false;
#endif

        public event Action<string>? OnError;

        public static List<CameraDeviceInfo> GetAvailableCameras(int maxProbeCount = 5)
        {
            var cameras = new List<CameraDeviceInfo>();

#if USE_OPENCV
            for (int index = 0; index < maxProbeCount; index++)
            {
                bool opened = TryProbeCamera(index, VideoCaptureAPIs.DSHOW);
                if (!opened && index == 0)
                {
                    opened = TryProbeCamera(index, VideoCaptureAPIs.ANY);
                }

                if (opened)
                {
                    cameras.Add(new CameraDeviceInfo
                    {
                        Index = index,
                        Name = $"Camera {index + 1} (Thiết bị #{index})"
                    });
                }
                else if (index > 0)
                {
                    break;
                }
            }
#endif
            return cameras;
        }

#if USE_OPENCV
        private static bool TryProbeCamera(int index, VideoCaptureAPIs api)
        {
            try
            {
                using var probe = new VideoCapture(index, api);
                if (!probe.IsOpened())
                    return false;

                probe.Release();
                return true;
            }
            catch
            {
                return false;
            }
        }
#endif

        public bool Start(int cameraIndex, PictureBox previewBox, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (_disposed)
            {
                errorMessage = "CameraHelper đã bị giải phóng.";
                return false;
            }

            if (previewBox == null)
            {
                errorMessage = "PictureBox hiển thị camera không hợp lệ.";
                return false;
            }

#if USE_OPENCV
            Stop();

            VideoCapture? capture = OpenVideoCapture(cameraIndex, out errorMessage);
            if (capture == null)
                return false;

            _previewBox = previewBox;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _isRunning = true;
            Interlocked.Exchange(ref _uiUpdatePending, 0);

            _captureTask = Task.Run(() => CaptureLoop(capture, token), token);
            return true;
#else
            errorMessage = "Chưa tích hợp OpenCvSharp4. Vui lòng dùng nút 'Chọn ảnh' để đính kèm ảnh Check-In.";
            return false;
#endif
        }

#if USE_OPENCV
        private static VideoCapture? OpenVideoCapture(int cameraIndex, out string errorMessage)
        {
            errorMessage = string.Empty;

            try
            {
                var capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
                if (!capture.IsOpened())
                {
                    capture.Dispose();
                    capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.ANY);
                }

                if (!capture.IsOpened())
                {
                    capture.Dispose();
                    errorMessage = $"Không thể mở Camera #{cameraIndex}. Camera có thể chưa kết nối hoặc đang bị ứng dụng khác chiếm dụng.";
                    return null;
                }

                capture.Set(VideoCaptureProperties.FrameWidth, 640);
                capture.Set(VideoCaptureProperties.FrameHeight, 480);
                return capture;
            }
            catch (Exception ex)
            {
                errorMessage = $"Lỗi khởi tạo Camera #{cameraIndex}: {ex.Message}";
                return null;
            }
        }

        private void CaptureLoop(VideoCapture capture, CancellationToken token)
        {
            const int maxConsecutiveEmptyFrames = 50;
            int emptyFrameCount = 0;

            using var frame = new Mat();

            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (!capture.Read(frame) || frame.Empty())
                    {
                        emptyFrameCount++;
                        if (emptyFrameCount >= maxConsecutiveEmptyFrames)
                        {
                            OnError?.Invoke("Không nhận được khung hình từ camera (camera bị ngắt kết nối hoặc bị ứng dụng khác chiếm dụng).");
                            break;
                        }

                        Thread.Sleep(30);
                        continue;
                    }

                    emptyFrameCount = 0;

                    lock (_syncLock)
                    {
                        _latestFrame?.Dispose();
                        _latestFrame = frame.Clone();
                    }

                    PushPreviewToPictureBox(frame, token);
                    Thread.Sleep(33);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    OnError?.Invoke("Lỗi luồng camera: " + ex.Message);
                }
            }
            finally
            {
                _isRunning = false;

                try { capture.Release(); } catch { }
                capture.Dispose();
            }
        }

        private void PushPreviewToPictureBox(Mat frame, CancellationToken token)
        {
            PictureBox? target = _previewBox;
            if (target == null || target.IsDisposed || !target.IsHandleCreated || token.IsCancellationRequested)
                return;

            if (Interlocked.CompareExchange(ref _uiUpdatePending, 1, 0) != 0)
                return;

            Bitmap? bitmap = null;

            try
            {
                bitmap = BitmapConverter.ToBitmap(frame);

                target.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        if (!token.IsCancellationRequested && !target.IsDisposed)
                        {
                            Image? oldImage = target.Image;
                            target.Image = bitmap;
                            bitmap = null;
                            oldImage?.Dispose();
                        }
                    }
                    finally
                    {
                        bitmap?.Dispose();
                        Interlocked.Exchange(ref _uiUpdatePending, 0);
                    }
                }));
            }
            catch
            {
                bitmap?.Dispose();
                Interlocked.Exchange(ref _uiUpdatePending, 0);
            }
        }
#endif

        public CapturedImageResult CaptureAndSave(
            string maNV,
            string relativeFolder = "Images/CheckIn",
            int jpegQuality = 80)
        {
#if USE_OPENCV
            Mat? snapshot = null;

            try
            {
                lock (_syncLock)
                {
                    if (_latestFrame != null && !_latestFrame.Empty())
                    {
                        snapshot = _latestFrame.Clone();
                    }
                }

                if (snapshot == null || snapshot.Empty())
                {
                    throw new InvalidOperationException("Chưa có khung hình từ camera để chụp.");
                }

                DateTime now = DateTime.Now;
                string safeMaNV = SanitizeFileSegment(string.IsNullOrWhiteSpace(maNV) ? "UNKNOWN" : maNV.Trim());
                string fileName = $"{safeMaNV}_{now:yyyyMMdd_HHmmss}.jpg";

                string normalizedRelativeFolder = relativeFolder.Replace('\\', '/').Trim('/');
                string diskFolder = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    normalizedRelativeFolder.Replace('/', Path.DirectorySeparatorChar));

                Directory.CreateDirectory(diskFolder);

                string fullPath = Path.Combine(diskFolder, fileName);
                string relativePath = string.IsNullOrEmpty(normalizedRelativeFolder)
                    ? fileName
                    : $"{normalizedRelativeFolder}/{fileName}";

                var encodeParams = new[]
                {
                    new ImageEncodingParam(ImwriteFlags.JpegQuality, Math.Clamp(jpegQuality, 30, 100))
                };

                Cv2.ImEncode(".jpg", snapshot, out byte[] jpgBytes, encodeParams);
                if (jpgBytes == null || jpgBytes.Length == 0)
                {
                    throw new InvalidOperationException("Không thể mã hóa ảnh chụp sang định dạng JPEG.");
                }

                File.WriteAllBytes(fullPath, jpgBytes);
                string base64 = Convert.ToBase64String(jpgBytes);

                return new CapturedImageResult
                {
                    RelativePath = relativePath,
                    FullPath = fullPath,
                    Base64String = base64,
                    CapturedAt = now
                };
            }
            finally
            {
                snapshot?.Dispose();
            }
#else
            throw new NotSupportedException("OpenCvSharp4 chưa được kích hoạt.");
#endif
        }

        /// <summary>
        /// Hỗ trợ nạp ảnh từ file trên máy (dùng khi không có webcam vật lý hoặc chọn ảnh minh họa).
        /// </summary>
        public static CapturedImageResult LoadAndEncodeImageFile(
            string sourceFilePath,
            string maNV,
            string relativeFolder = "Images/CheckIn")
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                throw new FileNotFoundException("Không tìm thấy file ảnh.", sourceFilePath);

            using Image original = Image.FromFile(sourceFilePath);
            int maxWidth = 800;
            int targetWidth = original.Width;
            int targetHeight = original.Height;
            if (original.Width > maxWidth)
            {
                targetWidth = maxWidth;
                targetHeight = (int)Math.Round(original.Height * (maxWidth / (double)original.Width));
            }

            using var resized = new Bitmap(targetWidth, targetHeight);
            using (Graphics g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, targetWidth, targetHeight);
            }

            DateTime now = DateTime.Now;
            string safeMaNV = SanitizeFileSegment(string.IsNullOrWhiteSpace(maNV) ? "UNKNOWN" : maNV.Trim());
            string fileName = $"{safeMaNV}_{now:yyyyMMdd_HHmmss}.jpg";

            string normalizedRelativeFolder = relativeFolder.Replace('\\', '/').Trim('/');
            string diskFolder = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                normalizedRelativeFolder.Replace('/', Path.DirectorySeparatorChar));

            Directory.CreateDirectory(diskFolder);
            string fullPath = Path.Combine(diskFolder, fileName);
            string relativePath = $"{normalizedRelativeFolder}/{fileName}";

            using var ms = new MemoryStream();
            resized.Save(ms, ImageFormat.Jpeg);
            byte[] jpgBytes = ms.ToArray();
            File.WriteAllBytes(fullPath, jpgBytes);

            return new CapturedImageResult
            {
                RelativePath = relativePath,
                FullPath = fullPath,
                Base64String = Convert.ToBase64String(jpgBytes),
                CapturedAt = now
            };
        }

        public void Stop()
        {
#if USE_OPENCV
            _isRunning = false;

            CancellationTokenSource? cts = _cts;
            _cts = null;

            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
            }

            Task? captureTask = _captureTask;
            _captureTask = null;

            if (captureTask != null)
            {
                try { captureTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
            }

            cts?.Dispose();

            lock (_syncLock)
            {
                _latestFrame?.Dispose();
                _latestFrame = null;
            }

            ClearPreviewSafely();
#endif
        }

#if USE_OPENCV
        private void ClearPreviewSafely()
        {
            PictureBox? target = _previewBox;
            _previewBox = null;

            if (target == null || target.IsDisposed)
                return;

            void ClearAction()
            {
                if (target.IsDisposed)
                    return;

                Image? oldImage = target.Image;
                target.Image = null;
                oldImage?.Dispose();
            }

            try
            {
                if (target.InvokeRequired)
                {
                    if (target.IsHandleCreated)
                        target.BeginInvoke(new Action(ClearAction));
                }
                else
                {
                    ClearAction();
                }
            }
            catch
            {
            }
        }
#endif

        private static string SanitizeFileSegment(string value)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            char[] buffer = value.ToCharArray();

            for (int i = 0; i < buffer.Length; i++)
            {
                if (Array.IndexOf(invalidChars, buffer[i]) >= 0 ||
                    buffer[i] == '/' ||
                    buffer[i] == '\\' ||
                    buffer[i] == ' ')
                {
                    buffer[i] = '_';
                }
            }

            return new string(buffer);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Stop();
        }
    }
}
