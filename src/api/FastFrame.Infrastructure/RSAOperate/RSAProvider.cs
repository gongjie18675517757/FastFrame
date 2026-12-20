using FastFrame.Infrastructure.Resource;
using Microsoft.Extensions.Options;
using System.Text;


namespace FastFrame.Infrastructure.RSAOperate
{
    public class RSAProvider : IDisposable
    {
        private readonly IDisposable disposable;
        private RSAHelper rsa;

        /// <summary>
        /// 公钥
        /// </summary>
        public string PublicKey { get; private set; }

        public RSAProvider(IOptionsMonitor<RSAConfig> optionsMonitor)
        {
            disposable = optionsMonitor.OnChange(Init);
            Init(optionsMonitor.CurrentValue);
        }

        private void Init(RSAConfig rSAConfig)
        {
            if (rSAConfig.PrivateKeyFileName.IsNullOrWhiteSpace())
                throw new InvalidOperationException("rsaConfig:privateKeyFileName 未配置，请由部署侧注入私钥路径");

            var private_key_path = IResourceProvider.GetRuntimeDirectory(rSAConfig.PrivateKeyFileName);
            var public_key_path = IResourceProvider.GetRuntimeDirectory(rSAConfig.PublicKeyFileName);
            if (!File.Exists(private_key_path))
                throw new InvalidOperationException($"未找到RSA私钥文件:{private_key_path}，请检查rsaConfig:privateKeyFileName配置");
            if (!File.Exists(public_key_path))
                throw new InvalidOperationException($"未找到RSA公钥文件:{public_key_path}，请检查rsaConfig:publicKeyFileName配置");

            var privateKey = File.ReadAllText(private_key_path);
            PublicKey = File.ReadAllText(public_key_path);

            rsa?.Dispose();
            rsa = new RSAHelper(RSAType.RSA2, Encoding.UTF8, privateKey, PublicKey);
        }

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public byte[] Encrypt(byte[] input)
        {
            return rsa.Encrypt(input);
        }

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public string Encrypt(string input)
        {
            return rsa.Encrypt(input);
        }

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public byte[] Decrypt(byte[] input)
        {
            return rsa.Decrypt(input);
        }

        /// <summary>
        /// 加密
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public string Decrypt(string input)
        {
            return rsa.Decrypt(input);
        }

        public void Dispose()
        {
            disposable?.Dispose();
            rsa?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
