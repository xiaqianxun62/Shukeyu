using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;

namespace ShukeyuNet.Api.Services;

/// <summary>通用图片上传：落盘到 uploads 目录并生成 xxx_thumb.jpg，返回 /uploads/xxx。</summary>
public sealed class PhotoUploadService(IOptions<AppOptions> options)
{
    private static readonly HashSet<string> Allowed =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    private readonly AppOptions _options = options.Value;

    public async Task<string> UploadAsync(IFormFile file, string prefix, CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            throw new BizException(ErrorCodes.ParamError, "图片文件不能为空");
        }
        if (file.Length > _options.Upload.MaxSize)
        {
            throw new BizException(ErrorCodes.ParamError, "文件大小超过限制");
        }
        var ext = Path.GetExtension(file.FileName);
        if (!Allowed.Contains(ext))
        {
            throw new BizException(ErrorCodes.ParamError, "仅支持 jpg/jpeg/png/webp/gif 格式");
        }

        var dir = Path.IsPathRooted(_options.Upload.Dir)
            ? _options.Upload.Dir
            : Path.Combine(AppContext.BaseDirectory, _options.Upload.Dir);
        Directory.CreateDirectory(dir);
        var fileName = $"{prefix}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Random.Shared.Next(10000):D4}{ext}";
        var target = Path.Combine(dir, fileName);

        await using (var stream = File.Create(target))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        if (!ext.Equals(".gif", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var image = await Image.LoadAsync(target, cancellationToken);
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(800, 800),
                    Mode = ResizeMode.Max,
                }));
                await image.SaveAsync(Path.Combine(dir, Path.GetFileNameWithoutExtension(fileName) + "_thumb.jpg"), cancellationToken);
            }
            catch (Exception)
            {
                // 缩略图失败不阻断主流程，前端 SmartImage 会降级到原图
            }
        }

        return _options.Upload.UrlPrefix.TrimEnd('/') + "/" + fileName;
    }
}
