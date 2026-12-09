namespace ClownFish.Log.Writers;

// 使用方法：
// log.config:  <Writer Name="http" Type="ClownFish.Log.Writers.HttpJsonWriter, ClownFish.net" />         // 默认已添加
// app.config:  ClownFish_Log_WritersMap = OprLog=http;*=null
// app.config:  ClownFish_Log_HttpJsonWriter_UploadUrl = http://loggate-svc/api/loggate/save/{datatype}   // 设置服务端接收日志数据的URL地址

// 说明：       {datatype} 是日志数据类型的占位符，服务端可以根据这个值来区分不同类型的日志数据，
//              也可以不指定{datatype}，服务端可以从请求头中获取 x-datatype 值来区分不同类型的日志数据


/// <summary>
/// 日志写入器，将日志数据以JSON格式通过HTTP协议发送到指定的服务端
/// </summary>
public sealed class HttpJsonWriter : ILogWriter
{
    private string _url;
    private string _urlOprlog;
    private bool _urlIncludePlaceholder;
    private readonly Dictionary<string, string> _urlDict = new Dictionary<string, string>(8);

    private static readonly int s_batchSize = Settings.GetUInt("ClownFish_Log_HttpJsonWriter_BatchSize", 3 * 1024 * 1024);
    private static readonly bool s_showError = Settings.GetBool("ClownFish_Log_HttpJsonWriter_ShowError", 1);

    void ILogWriter.Init(LogConfiguration config, Type dataType)
    {
        string uploadUrl = Settings.GetSetting("ClownFish_Log_HttpJsonWriter_UploadUrl");

        if( InitUrl(uploadUrl) == 0 ) {
            Console2.Info("##### 由于没有配置 ClownFish_Log_HttpJsonWriter_UploadUrl 参数，HttpJsonWriter 将忽略所有调用！");
            return;
        }

        if( config != null ) {   // 仅在框架初始化时输出日志。 允许在应用代码中new出来使用，这种场景就不输出日志了
            Console2.Info($"{this.GetType().FullName} Init OK, BatchSize: {s_batchSize}, ShowError: {s_showError},  upload url: {uploadUrl}");
        }
    }

    internal int InitUrl(string uploadUrl)
    {
        string url = (uploadUrl ?? "").TrimEnd('/');

        if( url.IsNullOrEmpty() ) {
            return 0;
        }

        // 允许只配置一个站点根网址，这里再补全完整的上传地址
        if( UrlHasPath(url) == false )
            url = url + "/v20/api/loggate/save/{datatype}";   // 兼容以前的Nebula日志网关的URL地址

        _urlIncludePlaceholder = url.IndexOf("{datatype}", StringComparison.Ordinal) >= 0;

        _url = url.AddUrlQueryArgs("app", EnvUtils.GetAppName());

        // 下面2个地址使用的机率非常大，所以用2个变量来缓存结果，避免反复调用 string.Replace
        _urlOprlog = _url.Replace("{datatype}", "OprLog");   // {datatype} 可能不存在
        return 1;
    }


    internal bool UrlHasPath(string url)
    {
        if( url[0] == '/' )    // 相对路径，说明有路径
            return true;

        Uri uri = new Uri(url, UriKind.Absolute);
        return uri.AbsolutePath.HasValue() && uri.AbsolutePath != "/";
    }

    internal string GetInvokeUrl(string dataType)
    {
        if( dataType == "OprLog" )
            return _urlOprlog;

        //return _url.Replace("{datatype}", dataType);

        if( _urlDict.TryGetValue(dataType, out string value) == false ) {
            value = _url.Replace("{datatype}", dataType);
            _urlDict[dataType] = value;
        }
        return value;
    }

    void ILogWriter.WriteList<T>(List<T> list)
    {
        if( _url.IsNullOrEmpty() || list.IsNullOrEmpty() )
            return;

        string url = _urlIncludePlaceholder ? GetInvokeUrl(typeof(T).Name) : _url;

        WriteList0(list, url);
    }


    // ILogWriter.WriteList 方法是由一个后台纯程调用的，可以认为是 “异步” 调用
    // 有些场景下，比如客户端在一些特殊时刻需要一种“同步调用”的方式来上传日志数据，为了避免日志数据还没有发送完就退出了。
    // 那么可以直接调用下面的 SyncWriteList 方法

    /// <summary>
    /// 将日志数据列表以JSON格式通过HTTP协议发送到指定的服务端
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="list"></param>
    /// <param name="url"></param>
    /// <returns>返回一个负数表示在上传日志时遇到的错误次数，返回0表示没有错误，不会有大于0的数字</returns>
    public int SyncWrite<T>(List<T> list, string url = null) where T : class, IMsgObject
    {
        if( list.IsNullOrEmpty() )
            return 0;

        if( url.IsNullOrEmpty() ) {
            if( _url.HasValue() )   // 已调用过 Init 方法
                url = _urlIncludePlaceholder ? GetInvokeUrl(typeof(T).Name) : _url;
            else
                return -1;    // 没有指定上传地址，也没有调用过 Init 方法，无法发送日志数据
        }

        return WriteList0(list, url);
    }

    private int WriteList0<T>(List<T> list, string url) where T : class, IMsgObject
    {
        int errorCount = 0;
        // 如果网络中断，或者服务端挂了，整个数据包就一起丢弃，避免无用的重试。
        try {
            // 按照指定大小，将列表中的元素先做JSON序列化，然后再拼接成一个字符串
            DataSpliter<T> spliter = new DataSpliter<T>(list, s_batchSize);

            while( spliter.IsEnd == false ) {
                using( MemoryStream stream = MemoryStreamPool.GetStream() ) {

                    int len = 0;
                    using( StreamWriter writer = stream.CreateGzipWriter(4096) ) {
                        len = spliter.GetNextPart(writer);
                    }

                    if( len <= 0 ) {
                        break;   // 应该是不会到这里了~~~
                    }

                    errorCount += SendBatch<T>(url, stream);
                }
            }

            ClownFishCounters.Logging.HttpJsonWriteCount.Add(list.Count);
        }
        catch( Exception ex ) {
            if( s_showError ) {
                Console2.Warnning("HttpJsonWriter.WriteList ERROR: " + ex.ToString());
            }
        }
        return errorCount;
    }

    internal List<HttpResult<string>> ResponseOutTest;  // 仅用于单元测试，方便检查服务端返回的结果

    private int SendBatch<T>(string url, MemoryStream ms)
    {
        HttpOption httpOption = CreateHttpOption(url, ms, typeof(T), out string returnId);

        try {
            HttpResult<string> result = SendRequest(httpOption);

            ResponseOutTest?.Add(result);

            CheckResponse(result, returnId);
            return 0; // 没有遇到错误
        }
        catch( Exception ex ) {
            if( s_showError ) {
                // 这里不显示完整的“调用堆栈”，是因为调用点已经非常明确，完全可以根据下面的“特征字符串”找到是这里发生的异常
                Console2.Warnning("HttpJsonWriter.SendBatch ERROR: " + ex.Message);
            }
            return -1;
        }
    }



    /// <summary>
    /// 创建HttpOption对象
    /// </summary>
    /// <param name="url"></param>
    /// <param name="ms"></param>
    /// <param name="dataType"></param>
    /// <param name="returnId"></param>
    /// <returns></returns>
    private static HttpOption CreateHttpOption(string url, MemoryStream ms, Type dataType, out string returnId)
    {
        returnId = Guid.NewGuid().ToString("N");

        HttpOption httpOption = new HttpOption {
            Method = "POST",
            Url = url,
            Format = SerializeFormat.None,
            Data = ms,
            Timeout = HttpClientDefaults.HttpJsonWriterTimeout
        };

        // 说明：json lines 还没有形成【技术标准】，
        // 有些人建议使用 application/jsonl 例如：https://jsonlines.org/
        // 有些人建议使用 application/json-seq 例如：https://www.atatus.com/glossary/jsonl/
        // 有些人建议使用 application/x-ndjson 例如：http://ndjson.org/，  https://github.com/jshttp/mime-db/issues/224

        // 2024-07-22 补充：按 ChatGPT 说法：
        // application/json-seq:  是一个较为宽泛的媒体类型，可能在实际使用中有不同的实现方式。
        // application/x-ndjson:  是一种更为具体和标准化的格式，要求每个 JSON 对象用换行符分隔，适合于流式处理。
        // 因此后者的定义更明确，这里就采用后者

        httpOption.Headers.Add("Content-Type", RequestContentType.Ndjson);
        httpOption.Headers.Add("Content-Encoding", "gzip");
        httpOption.Headers.Add("x-datatype", dataType.FullName);
        httpOption.Headers.Add("x-returnid", returnId);

        return httpOption;
    }


    /// <summary>
    /// 发送HTTP请求前的回调委托。
    /// 典型使用场景：添加“身份凭证”
    /// </summary>
    public static Action<HttpOption> OnSendRequest;

    private HttpResult<string> SendRequest(HttpOption httpOption)
    {
        OnSendRequest?.Invoke(httpOption);

        HttpResult<string> result = httpOption.GetResult<HttpResult<string>>(HttpRetry.Create(2, 500));
        return result;
    }


    /// <summary>
    /// 检查服务端返回的结果是否符合约定
    /// </summary>
    /// <param name="result"></param>
    /// <param name="returnId"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    internal static int CheckResponse(HttpResult<string> result, string returnId)
    {
        int number = result.Result.TryToInt();
        if( number < 1 )
            throw new InvalidOperationException("日志服务端没有按照约定的方式返回结果，返回结果不是一个有效的数字: " + result.Result.SubstringN(15));

        string[] values = result.Headers.GetValues("x-returnid");
        if( values.IsNullOrEmpty() || values.FirstOrDefault() != returnId )
            throw new InvalidOperationException("日志服务端没有按照约定的方式返回结果，或者请求没有到达日志服务端(被防火墙拦截)！");

        return number;
    }
}


