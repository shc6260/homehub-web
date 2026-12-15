using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using HomeHubWeb;
using HomeHubWeb.Features.Calendar.Services;
using HomeHubWeb.Features.Calendar.ViewModels;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var appBase = new Uri(builder.HostEnvironment.BaseAddress);
var apiBase = builder.Configuration["CalendarApi:BaseAddress"] ?? "/api/";
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(appBase, apiBase.TrimEnd('/') + "/")
});
builder.Services.AddScoped<ICalendarEventService, CalendarApiService>();
builder.Services.AddScoped<EventTypeApiService>();
builder.Services.AddScoped<ScheduleImportApiService>();
builder.Services.AddTransient<CalendarViewModel>();

await builder.Build().RunAsync();
