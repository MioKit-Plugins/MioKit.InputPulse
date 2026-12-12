using InputPulse.Services;
using InputPulse.Views;

namespace InputPulse;

public class InputPulseRegister : RegisterBase<InputPulseRegister>
{
    public override void RegisterService(ContainerBuilder builder, IServiceCollection services)
    {
        var plugin = new InputPulsePlugin();

        builder.RegisterInstance(plugin)
            .As<IPlugin>()
            .Keyed<IPlugin>(InputPulseConst.PluginId)
            .As(plugin.GetType());

        builder.RegisterType<InputRecorder>().AsSelf().As<IPluginLifecycleComponent>().SingleInstance();
        builder.RegisterType<PanelResources>().AsSelf().SingleInstance();
        services.AddSingleton<DashboardService>();

        // ServiceBridge uses these descriptors to discover the services resolved by the plugin scope.
        builder.RegisterType<PluginWebView>().WithParameter(new TypedParameter(typeof(IServiceCollection), services));
    }
}
