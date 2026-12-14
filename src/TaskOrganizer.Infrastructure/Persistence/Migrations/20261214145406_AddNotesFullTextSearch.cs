using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaskOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotesFullTextSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tabla FTS5 sobre título y descripción; "remove_diacritics" hace la búsqueda insensible a tildes.
            migrationBuilder.Sql(
                "CREATE VIRTUAL TABLE NotesFts USING fts5(NoteId UNINDEXED, Title, Description, tokenize = 'unicode61 remove_diacritics 2');");
            migrationBuilder.Sql(
                "INSERT INTO NotesFts(NoteId, Title, Description) SELECT Id, Title, COALESCE(Description, '') FROM Notes;");
            migrationBuilder.Sql("""
                CREATE TRIGGER Notes_fts_insert AFTER INSERT ON Notes BEGIN
                    INSERT INTO NotesFts(NoteId, Title, Description) VALUES (new.Id, new.Title, COALESCE(new.Description, ''));
                END;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER Notes_fts_delete AFTER DELETE ON Notes BEGIN
                    DELETE FROM NotesFts WHERE NoteId = old.Id;
                END;
                """);
            // Solo al cambiar el texto: mover o completar una nota no toca el índice.
            migrationBuilder.Sql("""
                CREATE TRIGGER Notes_fts_update AFTER UPDATE OF Title, Description ON Notes
                WHEN old.Title IS NOT new.Title OR old.Description IS NOT new.Description BEGIN
                    DELETE FROM NotesFts WHERE NoteId = old.Id;
                    INSERT INTO NotesFts(NoteId, Title, Description) VALUES (new.Id, new.Title, COALESCE(new.Description, ''));
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS Notes_fts_insert;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS Notes_fts_delete;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS Notes_fts_update;");
            migrationBuilder.Sql("DROP TABLE IF EXISTS NotesFts;");
        }
    }
}
