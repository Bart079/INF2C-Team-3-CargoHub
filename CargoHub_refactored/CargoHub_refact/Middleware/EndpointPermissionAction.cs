namespace Project.Middleware;

public static class EndpointPermissionAction
{
    public static string? FromHttpMethod(string method)
    {
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method))
            return "get";
        if (HttpMethods.IsPost(method)) return "post";
        if (HttpMethods.IsPut(method)) return "put";
        if (HttpMethods.IsDelete(method)) return "delete";
        if (HttpMethods.IsPatch(method)) return "patch";
        return null;
    }
}
