using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Cache;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.MessageQueue;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Hubs
{
    public class MessageHub(ICacheProvider cacheProvider, IMessageQueue messageQueue, IIdentityManager identityManager, ILogger<MessageHub> logger) : Hub
    {
        /// <summary>
        /// 客户端上行消息的长度上限(64KB)
        /// </summary>
        private const int MaxClientMessageLength = 64 * 1024;

        /// <summary>
        /// 客户端发送给服务端的消息
        /// </summary>
        /// <param name="msg"></param>
        /// <returns></returns>
        public async Task ClientResponse(string msg)
        {
            /*只有通过身份校验的连接才能向消息总线发布*/
            if (Context.GetHttpContext()?.Items[ConstValuePool.Token_Name] is not CurrUser)
            {
                Context.Abort();
                return;
            }

            if (msg != null && msg.Length > MaxClientMessageLength)
            {
                logger.LogWarning("客户端消息超过长度上限，已丢弃。connectionId:{ConnectionId},长度:{Length}", Context.ConnectionId, msg.Length);
                return;
            }

            await messageQueue.PublishAsync(IMessageQueue.Client2ServiceMessage, msg);
        }


        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();
            var connectionId = Context.ConnectionId;
            var request = Context.GetHttpContext().Request;
            var token = request.Cookies[ConstValuePool.Token_Name];
            if (token.IsNullOrWhiteSpace())
            {
                /*不允许匿名连接*/
                Context.Abort();
                return;
            }

            var user = token.FromBase64().ToObject<CurrUser>();
            if (user == null || !await identityManager.ExistsTokenAsync(user.ToKen, Context.GetHttpContext().Connection.RemoteIpAddress))
            {
                await Clients.Caller.SendAsync("client.identity.expiration", "身份认证失败[IP地址不对]！!");
                Context.Abort();
                return;
            }

            Context.GetHttpContext().Items.Add(ConstValuePool.Token_Name, user);
            await UpdateUserState(user.Id, values => values.Add(connectionId));
            await Clients.Caller.SendAsync("client.onConnected", "signalR身份认证成功!");
        }

        private async Task UpdateUserState(string userId, Action<List<string>> action)
        {
            var values = await cacheProvider.HGetAsync<List<string>>(ConstValuePool.CacheUserMapKey, userId) ?? [];
            action(values);
            await cacheProvider.HSetAsync(ConstValuePool.CacheUserMapKey, userId, values, null);
        }

        public override async Task OnDisconnectedAsync(Exception exception)
        {
            await base.OnDisconnectedAsync(exception);
            var connectionId = Context.ConnectionId;
            if (Context.GetHttpContext().Items.TryGetValue(ConstValuePool.Token_Name, out var value) && value is CurrUser user)
            {
                await UpdateUserState(user.Id, values => values.Remove(connectionId));
            }
        }
    }
}
