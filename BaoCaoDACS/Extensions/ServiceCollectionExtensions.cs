using BAO_CAO.Models;
using BaoCaoDACS.Models;
using BaoCaoDACS.Reponsitory;
using BaoCaoDACS.Reponsitory.Services;
using BaoCaoDACS.Services;
using Microsoft.Extensions.ML;

namespace BaoCaoDACS.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        // === ML.NET MODEL LOADER ===
        var modelPath = Path.Combine(environment.WebRootPath, "Models", "match_predictor.zip");
        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"Không tìm thấy model ML tại: {modelPath}");

        services.AddPredictionEnginePool<MatchTrainingSample, MatchPredictionOutput>()
            .FromFile(modelName: MlModelNames.ModelName, filePath: modelPath, watchForChanges: false);

        services.AddScoped<INguoidungreponsitory, EFNguoiDungreponsitory>();
        services.AddScoped<IGiaiDaureponsitory, EFGiaiDauRepository>();
        services.AddScoped<ILoaiHinhreponsitory, EFLoaiHinheponsitory>();
        services.AddScoped<IKetquareponsitory, EFKetquareponsitory>();
        services.AddScoped<ITranDaureponsitory, EFTrandaureponsitory>();
        services.Configure<MomoOptionModel>(configuration.GetSection("MomoAPI"));
        services.AddScoped<ITournamentRegistrationService, TournamentRegistrationService>();
        services.AddScoped<IHomePageService, HomePageService>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<ITournamentDetailsService, TournamentDetailsService>();
        services.AddScoped<IParticipantProfileService, ParticipantProfileService>();
        services.AddScoped<IResultManagementService, ResultManagementService>();
        services.AddScoped<IScoringService, ScoringService>();
        services.AddSingleton<LiveScoreStore>();
        services.AddScoped<ILiveScoreService, LiveScoreService>();
        services.AddScoped<IScheduleRepairService, ScheduleRepairService>();
        services.AddScoped<IScoreFormOptionsService, ScoreFormOptionsService>();
        services.AddScoped<IImageUploadService, ImageUploadService>();
        services.AddScoped<IRankingService, EFRankingService>();
        services.AddScoped<IMatchPredictionService, EFMatchPredictionService>();
        services.AddScoped<IMatchCreationService, MatchCreationService>();
        services.AddScoped<ITournamentPlanService, TournamentPlanService>();
        services.AddScoped<IBracketPreviewService, BracketPreviewService>();
        services.AddScoped<IBracketGenerationService, BracketGenerationService>();
        services.AddScoped<IBracketProgressionService, BracketProgressionService>();
        services.AddScoped<IMomoService, MomoService>();
        services.AddHostedService<TournamentStatusBackgroundService>();
        services.AddScoped<IParticipantPaymentService, ParticipantPaymentService>();
        services.AddScoped<IVnPayService, VnPayService>();

        return services;
    }
}
