using Microsoft.EntityFrameworkCore;
using RequestLog.Models;
using System.IO;

namespace RequestLog.Data
{
    /// <summary>
    /// 录制数据库上下文
    /// </summary>
    public class RecordingDbContext : DbContext
    {
        public DbSet<RecordingSession> RecordingSessions { get; set; }
        public DbSet<RecordedAction> RecordedActions { get; set; }
        public DbSet<ElementInfo> ElementInfos { get; set; }
        public DbSet<NetworkRequest> NetworkRequests { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // 获取exe所在目录
            var exeDirectory = AppDomain.CurrentDomain.BaseDirectory;
            
            // 创建Data子目录存放数据库和其他数据文件
            var dataDirectory = Path.Combine(exeDirectory, "Data");
            Directory.CreateDirectory(dataDirectory);
            
            var dbPath = Path.Combine(dataDirectory, "recordings.db");
            
            optionsBuilder.UseSqlite($"Data Source={dbPath}");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 配置RecordingSession
            modelBuilder.Entity<RecordingSession>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
                entity.Property(e => e.BaseUrl).IsRequired().HasMaxLength(500);
                entity.Property(e => e.Status).HasConversion<int>();
                
                entity.HasMany(e => e.Actions)
                      .WithOne(e => e.Session)
                      .HasForeignKey(e => e.SessionId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // 配置ElementInfo
            modelBuilder.Entity<ElementInfo>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.TagName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.ElementId).HasMaxLength(200);
                entity.Property(e => e.ClassName).HasMaxLength(500);
                entity.Property(e => e.Hash).HasMaxLength(64);
                
                entity.HasIndex(e => e.Hash);
                
                entity.HasMany(e => e.Actions)
                      .WithOne(e => e.ElementInfo)
                      .HasForeignKey(e => e.ElementInfoId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            // 配置RecordedAction
            modelBuilder.Entity<RecordedAction>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Url).IsRequired().HasMaxLength(1000);
                entity.Property(e => e.PageTitle).HasMaxLength(200);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.ActionType).HasConversion<int>();
                
                entity.HasIndex(e => e.SessionId);
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.SequenceOrder);
            });

            // 配置NetworkRequest
            modelBuilder.Entity<NetworkRequest>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Method).IsRequired().HasMaxLength(10);
                entity.Property(e => e.Url).IsRequired().HasMaxLength(2000);
                entity.Property(e => e.StatusText).HasMaxLength(100);
                entity.Property(e => e.ContentType).HasMaxLength(100);
                entity.Property(e => e.InitiatorType).HasMaxLength(50);
                
                entity.HasIndex(e => e.SessionId);
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.Method);
                entity.HasIndex(e => e.StatusCode);
                
                entity.HasOne(e => e.Session)
                      .WithMany()
                      .HasForeignKey(e => e.SessionId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
        }

        /// <summary>
        /// 确保数据库已创建
        /// </summary>
        public async Task EnsureDatabaseCreatedAsync()
        {
            await Database.EnsureCreatedAsync();
        }
    }
}
