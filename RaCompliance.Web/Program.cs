using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Support;

var builder = WebApplication.CreateBuilder(args);

// 개발 PC는 user-secrets, 운영 서버는 환경 변수 ConnectionStrings__Default 로 설정 (README 참고)
var connection = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException(
        "DB 연결 문자열이 없습니다. 환경 변수 ConnectionStrings__Default 또는 user-secrets에 ConnectionStrings:Default 를 설정하세요.");

builder.Services.AddRazorPages()
    .AddMvcOptions(o => o.ModelBindingMessageProvider.UseKorean());
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();
