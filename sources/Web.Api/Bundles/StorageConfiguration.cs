using Shared.Interfaces.Services;

namespace Web.Api.Bundles
{
    public static class StorageConfiguration
    {
        /// <summary>Legt den Bucket an, falls "Storage:CreateBucketIfMissing" gesetzt ist (Dev).</summary>
        public static void EnsureStorage(this WebApplication app)
        {
            var storage = app.Services.GetRequiredService<IFileStorage>();
            storage.EnsureContainerExistsAsync().GetAwaiter().GetResult();
        }
    }
}
