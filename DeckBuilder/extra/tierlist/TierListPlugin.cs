using System.Windows.Forms;
using WeissDeckBuilder.Extras;

namespace TierListExtra
{
    /// <summary>
    /// T 表插件的入口。程序集里找公开、可实例化、无参构造的
    /// <see cref="IExtraPlugin"/>，所以这个类不需要注册。
    /// </summary>
    public sealed class TierListPlugin : IExtraPlugin
    {
        public Control CreateContent(IExtraHost host)
        {
            return new TierListPage(host);
        }
    }
}
