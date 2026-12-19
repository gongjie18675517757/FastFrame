using System;

namespace FastFrame.Infrastructure.Identity
{
    /// <summary>
    /// 租户上下文
    /// </summary>
    public interface ITenantContext
    {
        /// <summary>
        /// 当前租户ID(根租户为null)
        /// </summary>
        string TenantId { get; }

        /// <summary>
        /// 设置当前租户ID
        /// </summary>
        /// <param name="tenantId"></param>
        void Set(string tenantId);

        /// <summary>
        /// 压入租户ID，返回的对象释放时恢复上一个值(供非HTTP场景使用)
        /// </summary>
        /// <param name="tenantId"></param>
        /// <returns></returns>
        IDisposable Push(string tenantId);
    }

    /// <summary>
    /// 基于AsyncLocal的租户上下文
    /// </summary>
    public class TenantContext : ITenantContext
    {
        private static readonly AsyncLocal<string> current = new();

        public string TenantId => current.Value;

        public void Set(string tenantId)
        {
            current.Value = tenantId;
        }

        public IDisposable Push(string tenantId)
        {
            var previous = current.Value;
            current.Value = tenantId;
            return new RestoreScope(previous);
        }

        private sealed class RestoreScope(string previous) : IDisposable
        {
            public void Dispose()
            {
                current.Value = previous;
            }
        }
    }
}
