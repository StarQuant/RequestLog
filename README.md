# 网站操作录制工具

一个功能强大的网站操作录制工具，可以自动捕获用户在网页上的操作并存储到数据库中，为后续的自动化脚本生成提供数据基础。

## ✨ 主要功能

### 🎬 操作录制
- **实时录制**：自动捕获点击、输入、选择、导航等操作
- **智能元素识别**：支持多种元素定位策略（ID、CSS选择器、XPath）
- **操作去重**：相同元素信息自动复用，减少存储空间

### 📊 数据管理
- **会话管理**：创建、查看、删除录制会话
- **操作历史**：查看详细的操作记录
- **数据筛选**：按操作类型、URL、时间范围筛选
- **数据导出**：支持JSON格式导出

### 🔍 详情查看
- **操作详情**：查看操作的完整信息
- **元素信息**：显示页面元素的详细属性
- **一键复制**：快速复制选择器或操作信息

### 💾 数据存储
- **SQLite数据库**：轻量级本地存储
- **独立元素表**：优化存储结构，支持元素复用
- **完整关系**：会话、操作、元素三表关联

## 🚀 快速开始

### 环境要求
- Windows 10/11
- .NET 8.0 Runtime
- WebView2 Runtime（通常已预装）

### 运行步骤

1. **克隆项目**
   ```bash
   git clone <repository-url>
   cd RequestLog
   ```

2. **还原依赖**
   ```bash
   dotnet restore
   ```

3. **编译运行**
   ```bash
   dotnet build
   dotnet run
   ```

### 使用方法

1. **开始录制**
   - 输入会话名称和描述（可选）
   - 点击"🔴 开始录制"按钮
   - 在浏览器中正常操作网站

2. **查看数据**
   - 切换到"📋 操作历史"查看录制的操作
   - 点击操作查看详细信息
   - 使用筛选功能查找特定操作

3. **管理会话**
   - 在"🏠 会话管理"中查看所有录制会话
   - 选择会话查看其包含的操作
   - 删除不需要的会话

4. **导出数据**
   - 选择要导出的会话
   - 点击"📁 导出数据"
   - 选择JSON格式保存

## 🏗️ 技术架构

```
┌─────────────────────────────────────┐
│             WPF 用户界面            │
├─────────────────────────────────────┤
│  录制服务    │    数据库服务        │
├─────────────────────────────────────┤
│         Entity Framework            │
├─────────────────────────────────────┤
│           SQLite 数据库             │
└─────────────────────────────────────┘
```

### 核心组件

- **MainWindow.xaml**：主界面，标签页设计
- **RecordingService**：录制服务，处理WebView2交互
- **DatabaseService**：数据服务，管理SQLite数据库
- **Models**：数据模型（RecordingSession、RecordedAction、ElementInfo）

### 数据库结构

```sql
RecordingSessions (录制会话)
├── Id (主键)
├── Name (会话名称)
├── Description (描述)
├── StartTime, EndTime (时间)
├── BaseUrl (起始URL)
├── Status (状态)
└── ActionCount (操作数量)

RecordedActions (录制操作)
├── Id (主键)
├── SessionId (外键 → RecordingSessions)
├── ElementInfoId (外键 → ElementInfos)
├── ActionType (操作类型)
├── Timestamp (时间戳)
├── Url (页面URL)
├── Value (操作值)
└── Description (描述)

ElementInfos (元素信息)
├── Id (主键)
├── TagName (标签名)
├── ElementId, ClassName (属性)
├── CssSelector, XPath (选择器)
├── PositionX, PositionY (位置)
└── Hash (唯一标识)
```

## 📂 项目结构

```
RequestLog/
├── Models/                 # 数据模型
│   ├── RecordingSession.cs
│   ├── RecordedAction.cs
│   └── ElementInfo.cs
├── Services/              # 业务服务
│   ├── DatabaseService.cs
│   └── RecordingService.cs
├── Data/                  # 数据访问
│   └── RecordingDbContext.cs
├── Converters/            # 转换器
│   └── SessionStatusConverter.cs
├── MainWindow.xaml        # 主界面
├── MainWindow.xaml.cs     # 主界面逻辑
└── App.xaml              # 应用程序
```

## 🔧 配置说明

### 数据库位置
默认数据库位置：`%LocalAppData%\RequestLog\recordings.db`

### WebView2配置
用户数据目录：`%LocalAppData%\RequestLog\WebView2`

## 🎯 支持的操作类型

- **Click** - 点击操作
- **Input** - 文本输入
- **Select** - 下拉选择
- **NavigateTo** - 页面导航
- **Scroll** - 页面滚动
- **KeyPress** - 按键操作
- **Hover** - 鼠标悬停
- **DoubleClick** - 双击
- **RightClick** - 右键点击

## 📋 导出格式

### JSON格式示例
```json
{
  "Session": {
    "Id": "...",
    "Name": "登录测试",
    "Description": "测试用户登录流程",
    "StartTime": "2024-01-01T10:00:00",
    "EndTime": "2024-01-01T10:05:00",
    "BaseUrl": "https://example.com",
    "ActionCount": 5
  },
  "Actions": [
    {
      "Id": "...",
      "ActionType": "Click",
      "Timestamp": "2024-01-01T10:00:15",
      "Url": "https://example.com/login",
      "Description": "点击登录按钮",
      "ElementInfo": {
        "TagName": "button",
        "ElementId": "loginBtn",
        "CssSelector": "#loginBtn",
        "XPath": "//button[@id='loginBtn']"
      }
    }
  ]
}
```

## 🔮 未来规划

### 已计划功能
- [ ] CSV格式导出
- [ ] 脚本生成功能（Selenium、Playwright）
- [ ] 操作回放功能
- [ ] 录制时截图功能
- [ ] 网络请求监控

### 扩展可能
- [ ] 云端数据同步
- [ ] 团队协作功能
- [ ] API接口支持
- [ ] 插件系统

## 🐛 问题反馈

如果遇到问题或有建议，请通过以下方式反馈：
- 创建Issue描述问题
- 提供错误日志和操作步骤
- 说明操作系统和浏览器版本

## 📄 许可证

本项目采用 MIT 许可证，详见 LICENSE 文件。

---

**享受自动化测试的便利！** 🎉
