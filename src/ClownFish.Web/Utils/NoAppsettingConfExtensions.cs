using ClownFish.Base.Config;
using Microsoft.Extensions.Configuration;

namespace ClownFish.Web.Utils;


public static class NoAppsettingConfExtensions
{
    /// <summary>
    /// 不再使用 appsettings.json 文件，而是使用 app.config.ini 中的 [appsettings.json] 节来配置应用程序。
    /// </summary>
    /// <param name="builder"></param>
    /// <returns></returns>
    public static IConfigurationBuilder AddNoAppsettingConf(this IConfigurationBuilder builder)
    {
        builder.Add(new NoAppsettingConf());
        return builder;
    }
}

internal class NoAppsettingConf : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return new NoAppsettingConfProvider();
    }
}

internal class NoAppsettingConfProvider : ConfigurationProvider
{
    public NoAppsettingConfProvider()
    {
        Load();
    }

    public override void Load()
    {
        string iniFilePath = ConfigFile.AppConfigFileName;
        IniConfigData data = IniConfigFile.LoadFile(iniFilePath);

        IniSection section = data?.GetSection("appsettings.json");
        if( section != null ) {
            foreach( var item in section.Items )
                base.Data[item.Key] = item.Value;
        }
    }

    public void Add(string key, string value)
    {
        base.Data[key] = value;
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
    {
        return base.Data.GetEnumerator();
    }
}

