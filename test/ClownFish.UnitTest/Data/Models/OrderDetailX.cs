namespace ClownFish.UnitTest.Data.Models;

[DbEntity(Alias = "OrderDetails1")]
public partial class OrderDetailX1
{
    [DbColumn(PrimaryKey = true)]
    public int OrderID { get; set; }

    [DbColumn(PrimaryKey = true)]
    public int ProductID { get; set; }

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }
}


[DbEntity(Alias = "OrderDetails2")]
public partial class OrderDetailX2 : Entity
{
    [DbColumn(Identity = true)]
    public int OrderID { get; set; }

    [DbColumn(Identity = true)]
    public int ProductID { get; set; }

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    [DbColumn(Ignore = true)]
    public int X1 { get; set; }

    public int X2 {
        set => this.X1 = value;
    }

    public int X3 => this.X1;

    public int this[string x] {
        get => throw new NotImplementedException();
        set => throw new NotImplementedException();
    }
}



[DbEntity(Alias = "OrderDetail_x3")]
public class OrderDetailX3 : Entity
{
    [DbColumn(PrimaryKey = true)]
    public int RowId { get; set; }

    [DbColumn(Identity = true)]
    public int NewID { get; set; }

#if NET11_0_OR_GREATER
    // 在 .net 11 下会出现数据错误，导致测试失败，所以改成用 字符串 类型的默认值。
    // https://learn.microsoft.com/zh-cn/dotnet/core/compatibility/core-libraries/11/decimal-biginteger-floating-point-conversions
    // 另一个坑就是 decimal 不是基元类型，不能出现在 Attribute 的构造函数参数中，所以只能用字符串类型的默认值。
    [DbColumn(DefaultValue = "2.34")]
#else
    [DbColumn(DefaultValue = 2.34)]   // 注意：这个默认值是一个 double 类型，和属性类型 decimal 不匹配，但是ClownFish会自动转换
#endif

    // [DbColumn(DefaultValue = 2.34)]   // 这个属性的默认值是一个 double 类型，和属性类型 decimal 不匹配，
    public decimal UnitPrice { get; set; }

    [DbColumn(DefaultValue = 123, Alias = "Quantity2")]
    public int Quantity { get; set; }

    [DbColumn(DefaultValue = "abcd", Alias = null)]
    public string Remark { get; set; }

}


[DbEntity(Alias = "")]
public class OrderDetailX4 : Entity
{

}


public abstract class OrderDetailX5 : Entity
{

}

public sealed class OrderDetailX6 : Entity
{

}
