using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lrp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChatTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Idempotent: DevSeed previously created these tables outside EF history.
            migrationBuilder.Sql("""
                IF OBJECT_ID('chat_conversations', 'U') IS NULL
                CREATE TABLE chat_conversations (
                  id uniqueidentifier NOT NULL CONSTRAINT PK_chat_conversations PRIMARY KEY,
                  userId uniqueidentifier NOT NULL,
                  title nvarchar(200) NOT NULL,
                  createdAt datetime2 NOT NULL,
                  updatedAt datetime2 NOT NULL
                );
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_chat_conversations_userId')
                  CREATE INDEX IX_chat_conversations_userId ON chat_conversations(userId);

                IF OBJECT_ID('chat_messages', 'U') IS NULL
                CREATE TABLE chat_messages (
                  id uniqueidentifier NOT NULL CONSTRAINT PK_chat_messages PRIMARY KEY,
                  conversationId uniqueidentifier NOT NULL,
                  role nvarchar(20) NOT NULL,
                  content nvarchar(max) NOT NULL,
                  metadataJson nvarchar(max) NULL,
                  createdAt datetime2 NOT NULL,
                  CONSTRAINT FK_chat_messages_chat_conversations_conversationId
                    FOREIGN KEY (conversationId) REFERENCES chat_conversations(id) ON DELETE CASCADE
                );
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_chat_messages_conversationId')
                  CREATE INDEX IX_chat_messages_conversationId ON chat_messages(conversationId);
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_chat_messages_createdAt')
                  CREATE INDEX IX_chat_messages_createdAt ON chat_messages(createdAt);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID('chat_messages', 'U') IS NOT NULL DROP TABLE chat_messages;
                IF OBJECT_ID('chat_conversations', 'U') IS NOT NULL DROP TABLE chat_conversations;
                """);
        }
    }
}
