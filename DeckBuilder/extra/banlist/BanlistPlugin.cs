using System.Windows.Forms;
using WeissDeckBuilder.Extras;

namespace BanlistExtra
{
    /// <summary>
    /// 插件入口。ExtraLoader 会找公开、可实例化、无参构造的 IExtraPlugin，
    /// 用户第一次点开“禁限表”时才调用 <see cref="CreateContent"/>。
    /// </summary>
    public sealed class BanlistPlugin : IExtraPlugin
    {
        public Control CreateContent(IExtraHost host)
        {
            return new BanlistPage(host);
        }
    }
}
