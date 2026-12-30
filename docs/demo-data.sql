-- Dữ liệu mẫu để thử "Lập lịch toàn giải": 1 giải đang diễn ra, 62 vận động viên, Elo từ giải trước.
-- Chỉ dùng cho cơ sở dữ liệu thử nghiệm đã áp dụng migration.
IF EXISTS (SELECT 1 FROM Participants WHERE ParticipantID = 'VD001')
BEGIN
  PRINT N'Dữ liệu mẫu đã có sẵn.';
  RETURN;
END
SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON;
INSERT INTO loaiHinhThiDau(Name,MonVo) VALUES (N'Đối Kháng',N'Võ cổ truyền');
DECLARE @l int = SCOPE_IDENTITY(), @d date = CAST(DATEADD(hour,7,SYSUTCDATETIME()) AS date);
INSERT INTO Tournaments(Name,StartDate,EndDate,Location,HinhThucThiDau,DoiTuongThamGia,QuyMoiaiDa,BanToChuc,Phithamgia,Status,LoaiHinhThiDauId)
VALUES (N'Giải mùa trước',DATEADD(day,-90,@d),DATEADD(day,-88,@d),N'TP.HCM',N'Loại trực tiếp',N'Nam',N'64',N'Liên đoàn',0,'Completed',@l);
DECLARE @old int = SCOPE_IDENTITY();
INSERT INTO Tournaments(Name,StartDate,EndDate,Location,HinhThucThiDau,DoiTuongThamGia,QuyMoiaiDa,BanToChuc,Phithamgia,Status,LoaiHinhThiDauId)
VALUES (N'Giải Võ cổ truyền mở rộng',@d,DATEADD(day,2,@d),N'TP.HCM',N'Loại trực tiếp',N'Nam',N'64',N'Liên đoàn',0,'Ongoing',@l);
DECLARE @new int = SCOPE_IDENTITY(), @i int = 1;
WHILE @i <= 62
BEGIN
  DECLARE @u nvarchar(20) = CONCAT('demo-u',@i), @w float, @a int;
  SET @w = 48 + (@i*37 % 270)/10.0;
  SET @a = CASE WHEN @i%5=0 THEN 16 ELSE 18+(@i%15) END;
  INSERT INTO AspNetUsers(Id,Fullname,UserName,NormalizedUserName,EmailConfirmed,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount)
  VALUES(@u,CONCAT(N'Võ sĩ ',@i),@u,UPPER(@u),1,0,0,0,0);
  INSERT INTO Participants(ParticipantID,FullName,Club,CanNang,ChieuCao,tuoi,UserId,TournamentID)
  VALUES(CONCAT('VD',FORMAT(@i,'000')),CONCAT(N'Võ sĩ ',FORMAT(@i,'00')),CONCAT(N'CLB ',CHAR(65+@i%6)),CASE WHEN @i=62 THEN NULL ELSE @w END,170,@a,@u,@new);
  INSERT INTO TournamentRankings(Rating,Tier,MatchesPlayed,Wins,Losses,UpdatedAt,UserId,TournamentId)
  VALUES(900+(@i*53%400),1,3,2,1,DATEADD(day,-88,@d),@u,@old);
  SET @i += 1;
END
SELECT @new AS newTournament, COUNT(*) AS athletes FROM Participants;
