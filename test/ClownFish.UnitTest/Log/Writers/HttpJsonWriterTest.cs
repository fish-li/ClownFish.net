using ClownFish.Log.Writers;

namespace ClownFish.UnitTest.Log.Writers;

[TestClass]
public class HttpJsonWriterTest
{
    private static List<OprLog> CreateTestData()
    {
        List<OprLog> logs = new List<OprLog>();
        logs.Add(new OprLog {
            OprId = "79ac9c4110574453a8295a1f92679980",
            OprName = "aaaa"
        });
        logs.Add(new OprLog {
            OprId = "35fd6ab07dda4570843bf6dae51f00cd",
            OprName = "bbbb"
        });

        return logs;
    }

    [TestMethod]
    public void Test_InitUrl()
    {
        HttpJsonWriter writer = new HttpJsonWriter();

        int result1 = writer.InitUrl(null);
        Assert.AreEqual(0, result1);

        int result2 = writer.InitUrl("");
        Assert.AreEqual(0, result2);

        int result3 = writer.InitUrl("http://abc.com/");
        Assert.AreEqual(1, result3);
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/{datatype}?app=ClownFish.UnitTest", (string)writer.GetFieldValue("_url"));
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/OprLog?app=ClownFish.UnitTest", (string)writer.GetFieldValue("_urlOprlog"));

        HttpJsonWriter writer2 = new HttpJsonWriter();
        int result4 = writer2.InitUrl("http://abc.com/v20/api/loggate/save/{datatype}");
        Assert.AreEqual(1, result4);
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/{datatype}?app=ClownFish.UnitTest", (string)writer2.GetFieldValue("_url"));
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/OprLog?app=ClownFish.UnitTest", (string)writer2.GetFieldValue("_urlOprlog"));
    }


    [TestMethod]
    public void Test_UrlHasPath()
    {
        HttpJsonWriter writer = new HttpJsonWriter();

        bool result1 = writer.UrlHasPath("http://abc.com");
        Assert.IsFalse(result1);

        bool result2 = writer.UrlHasPath("http://abc.com/");
        Assert.IsFalse(result2);

        bool result3 = writer.UrlHasPath("http://abc.com/v20/api/loggate/save/{datatype}");
        Assert.IsTrue(result3);

        bool result4 = writer.UrlHasPath("/v20/api/loggate/save");
        Assert.IsTrue(result4);
    }

    [TestMethod]
    public void Test_GetInvokeUrl()
    {
        HttpJsonWriter writer = new HttpJsonWriter();
        writer.InitUrl("http://abc.com/v20/api/loggate/save/{datatype}");

        string url1 = writer.GetInvokeUrl("OprLog");
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/OprLog?app=ClownFish.UnitTest", url1);

        string url2 = writer.GetInvokeUrl("OtherLog");
        Assert.AreEqual("http://abc.com/v20/api/loggate/save/OtherLog?app=ClownFish.UnitTest", url2);
    }

    [TestMethod]
    public void Test_SyncWriteList()
    {
        List<OprLog> logs = CreateTestData();

        HttpJsonWriter writer = new HttpJsonWriter();
        writer.ResponseOutTest = new List<HttpResult<string>>();

        int errorCount = writer.SyncWrite(logs, "http://www.fish-test.com/show-request2.aspx");
        string response = writer.ResponseOutTest.First().Result;
        //Console.WriteLine(response);

        Assert.IsTrue(response.Contains("Content-Length ="));
        Assert.IsTrue(response.Contains("Content-Type = application/x-ndjson"));
        Assert.IsTrue(response.Contains("Content-Encoding = gzip"));
        Assert.IsTrue(response.Contains("x-datatype = ClownFish.Log.Logging.OprLog"));
        Assert.IsTrue(response.Contains("x-returnid ="));
        Assert.AreEqual(-1, errorCount);  // url不是有效的loggate，导致失败
    }

    [TestMethod]
    public void Test_SyncWriteList2()
    {
        List<OprLog> logs = CreateTestData();

        HttpJsonWriter writer = new HttpJsonWriter();
        writer.ResponseOutTest = new List<HttpResult<string>>();

        int errorCount = writer.SyncWrite(logs, null);
        Assert.AreEqual(-1, errorCount);
        Assert.AreEqual(0, writer.ResponseOutTest.Count);


        writer.InitUrl("http://www.fish-test.com/show-request2.aspx");
        int errorCount2 = writer.SyncWrite(logs, null);
        Assert.AreEqual(-1, errorCount2);
        Assert.AreEqual(1, writer.ResponseOutTest.Count);   // 请求确实是发出了


        logs.Clear();
        writer.ResponseOutTest.Clear();
        int errorCount3 = writer.SyncWrite(logs, "http://www.fish-test.com/show-request2.aspx");
        Assert.AreEqual(0, errorCount3);
        Assert.AreEqual(0, writer.ResponseOutTest.Count);
    }



    [TestMethod]
    public void Test_CreateHttpOption()
    {
        List<OprLog> logs = CreateTestData();

        HttpJsonWriter writer = new HttpJsonWriter();
        writer.InitUrl("http://www.fish-test.com/show-request2.aspx");
        writer.ResponseOutTest = new List<HttpResult<string>>();

        (writer as ILogWriter).WriteList(logs);

        string response = writer.ResponseOutTest.First().Result;
        //Console.WriteLine(response);

        Assert.IsTrue(response.Contains("Content-Length ="));
        Assert.IsTrue(response.Contains("Content-Type = application/x-ndjson"));
        Assert.IsTrue(response.Contains("Content-Encoding = gzip"));
        Assert.IsTrue(response.Contains("x-datatype = ClownFish.Log.Logging.OprLog"));
        Assert.IsTrue(response.Contains("x-returnid ="));
    }


    [TestMethod]
    public void Test_ErrorUrl()
    {
        List<OprLog> logs = CreateTestData();

        HttpJsonWriter writer = new HttpJsonWriter();
        writer.InitUrl("http://www.xxxxxxxxxxxxxx.com/show-request2.aspx");

        (writer as ILogWriter).WriteList(logs);

        // 确认异常不会抛出
    }

    [TestMethod]
    public void Test_CheckResponse()
    {
        InvalidOperationException err1 = MyAssert.IsError<InvalidOperationException>(() => {
            HttpResult<string> result = new HttpResult<string>(200, null, "-22");
            HttpJsonWriter.CheckResponse(result, "xxx");
        });
        Assert.IsTrue(err1.Message.Contains("日志服务端没有按照约定的方式返回结果，返回结果不是一个有效的数字: "));


        string returnId = Guid.NewGuid().ToString("N");

        InvalidOperationException err2 = MyAssert.IsError<InvalidOperationException>(() => {
            HttpResult<string> result2 = new HttpResult<string>(200, null, "123");
            HttpJsonWriter.CheckResponse(result2, returnId);
        });
        Assert.IsTrue(err2.Message == "日志服务端没有按照约定的方式返回结果，或者请求没有到达日志服务端(被防火墙拦截)！");


        InvalidOperationException err3 = MyAssert.IsError<InvalidOperationException>(() => {
            NameValueCollection headers = new NameValueCollection();
            headers.Add("x-returnid", "xxxxxxxxxxx");

            HttpResult<string> result3 = new HttpResult<string>(200, headers, "123");
            HttpJsonWriter.CheckResponse(result3, returnId);
        });
        Assert.IsTrue(err3.Message == "日志服务端没有按照约定的方式返回结果，或者请求没有到达日志服务端(被防火墙拦截)！");


        NameValueCollection headers = new NameValueCollection();
        headers.Add("x-returnid", returnId);
        HttpResult<string> result4 = new HttpResult<string>(200, headers, "123");
        Assert.AreEqual(123, HttpJsonWriter.CheckResponse(result4, returnId));
    }
}


