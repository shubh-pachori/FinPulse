using Microsoft.EntityFrameworkCore;
using FinPulse.Core.Entities;

namespace FinPulse.Infrastructure.Data
{
    public class FinPulseDbContext : DbContext
    {
        public FinPulseDbContext(DbContextOptions<FinPulseDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<Portfolio> Portfolios => Set<Portfolio>();
        public DbSet<Asset> Assets => Set<Asset>();
        public DbSet<Transaction> Transactions => Set<Transaction>();
        public DbSet<HistoricalPrice> HistoricalPrices => Set<HistoricalPrice>();
        public DbSet<DailyPortfolioBalance> DailyPortfolioBalances => Set<DailyPortfolioBalance>();
        public DbSet<RssFeed> RssFeeds => Set<RssFeed>();
        public DbSet<SentimentArticle> SentimentArticles => Set<SentimentArticle>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User Entity
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("users");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.Email).HasColumnName("email").IsRequired().HasMaxLength(255);
                entity.HasIndex(e => e.Email).IsUnique();
                entity.Property(e => e.PasswordHash).HasColumnName("password_hash").IsRequired();
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            });

            // Portfolio Entity
            modelBuilder.Entity<Portfolio>(entity =>
            {
                entity.ToTable("portfolios");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.UserId).HasColumnName("user_id");
                entity.Property(e => e.Name).HasColumnName("name").IsRequired().HasMaxLength(100);
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

                entity.HasOne(d => d.User)
                    .WithMany(p => p.Portfolios)
                    .HasForeignKey(d => d.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Asset Entity
            modelBuilder.Entity<Asset>(entity =>
            {
                entity.ToTable("assets");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.PortfolioId).HasColumnName("portfolio_id");
                entity.Property(e => e.Ticker).HasColumnName("ticker").IsRequired().HasMaxLength(20);
                entity.Property(e => e.AssetType).HasColumnName("asset_type").IsRequired().HasMaxLength(10);
                entity.Property(e => e.Quantity).HasColumnName("quantity").HasColumnType("numeric(18,8)");
                entity.Property(e => e.AverageBuyPrice).HasColumnName("average_buy_price").HasColumnType("numeric(18,4)");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

                entity.HasIndex(e => new { e.PortfolioId, e.Ticker }).IsUnique();

                entity.HasOne(d => d.Portfolio)
                    .WithMany(p => p.Assets)
                    .HasForeignKey(d => d.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Transaction Entity
            modelBuilder.Entity<Transaction>(entity =>
            {
                entity.ToTable("transactions");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.PortfolioId).HasColumnName("portfolio_id");
                entity.Property(e => e.Ticker).HasColumnName("ticker").IsRequired().HasMaxLength(20);
                entity.Property(e => e.TransactionType).HasColumnName("transaction_type").IsRequired().HasMaxLength(10);
                entity.Property(e => e.Quantity).HasColumnName("quantity").HasColumnType("numeric(18,8)");
                entity.Property(e => e.PricePerUnit).HasColumnName("price_per_unit").HasColumnType("numeric(18,4)");
                entity.Property(e => e.TransactionDate).HasColumnName("transaction_date");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

                entity.HasOne(d => d.Portfolio)
                    .WithMany(p => p.Transactions)
                    .HasForeignKey(d => d.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Historical Price (Partitioned Table - Composite Key)
            modelBuilder.Entity<HistoricalPrice>(entity =>
            {
                entity.ToTable("historical_prices");
                // In partitioned table, PK must contain partition column
                entity.HasKey(e => new { e.Ticker, e.Timestamp });
                entity.Property(e => e.Id).HasColumnName("id");
                entity.Property(e => e.Ticker).HasColumnName("ticker").IsRequired().HasMaxLength(20);
                entity.Property(e => e.Price).HasColumnName("price").HasColumnType("numeric(18,4)");
                entity.Property(e => e.Timestamp).HasColumnName("timestamp");
            });

            // Daily Portfolio Balance
            modelBuilder.Entity<DailyPortfolioBalance>(entity =>
            {
                entity.ToTable("daily_portfolio_balances");
                entity.HasKey(e => new { e.PortfolioId, e.BalanceDate });
                entity.Property(e => e.PortfolioId).HasColumnName("portfolio_id");
                entity.Property(e => e.BalanceDate).HasColumnName("balance_date");
                entity.Property(e => e.BalanceAmount).HasColumnName("balance_amount").HasColumnType("numeric(18,4)");

                entity.HasOne(d => d.Portfolio)
                    .WithMany(p => p.DailyBalances)
                    .HasForeignKey(d => d.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // RSS Feed Entity
            modelBuilder.Entity<RssFeed>(entity =>
            {
                entity.ToTable("rss_feeds");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.FeedUrl).HasColumnName("feed_url").IsRequired().HasMaxLength(500);
                entity.HasIndex(e => e.FeedUrl).IsUnique();
                entity.Property(e => e.SourceName).HasColumnName("source_name").IsRequired().HasMaxLength(100);
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");
            });

            // Sentiment Article Entity
            modelBuilder.Entity<SentimentArticle>(entity =>
            {
                entity.ToTable("sentiment_articles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
                entity.Property(e => e.FeedId).HasColumnName("feed_id");
                entity.Property(e => e.Title).HasColumnName("title").IsRequired().HasMaxLength(500);
                entity.Property(e => e.ArticleUrl).HasColumnName("article_url").IsRequired().HasMaxLength(1000);
                entity.HasIndex(e => e.ArticleUrl).IsUnique();
                entity.Property(e => e.PublishedDate).HasColumnName("published_date");
                entity.Property(e => e.SentimentScore).HasColumnName("sentiment_score").HasColumnType("numeric(3,2)");
                entity.Property(e => e.SentimentLabel).HasColumnName("sentiment_label").IsRequired().HasMaxLength(10);
                entity.Property(e => e.Summary).HasColumnName("summary");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

                entity.HasOne(d => d.Feed)
                    .WithMany(p => p.Articles)
                    .HasForeignKey(d => d.FeedId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
