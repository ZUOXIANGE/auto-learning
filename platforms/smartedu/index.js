(async () => {
    console.clear(); console.log("🚀 启动四川智慧教育平台刷课...");

    // 1. 劫持 Webpack 获取 Axios
    let r; (window[Object.keys(window).find(k => k.startsWith("webpackChunk"))] || []).push([[Date.now()], {}, e => r = e]);
    const axios = Object.keys(r.m).map(k => { try { return r(k) } catch (e) { } }).find(m => (m = m?.default || m) && m.get && m.post && m.interceptors)?.default || Object.keys(r.m).map(k => { try { return r(k) } catch (e) { } }).find(m => m && m.get && m.post && m.interceptors);
    if (!axios) return console.error("❌ 初始化失败");

    // 2. 获取任务 (兼容不同的响应结构)
    const cid = new URLSearchParams(location.search).get("courseId");
    const res = await axios.get(`/studyCourse/getCourseDetails?courseId=${cid}`);
    const chapters = (res.data?.returnData || res.returnData)?.chapters; // 修复: 兼容 res.data 和直接返回 res 的情况

    if (!chapters) return console.error("❌ 获取章节失败，请检查是否在课程详情页", res);

    const tasks = chapters.flatMap(c => c.studySubsections).filter(s => s.studyFiles.state != "3");
    console.log(`📋 发现 ${tasks.length} 个未完成任务`);

    // 3. 执行循环
    for (const [i, s] of tasks.entries()) {
        console.log(`▶️ [${i + 1}/${tasks.length}] ${s.name || 'Task'}`);
        let n = 0;
        while (true) {
            n++;
            try {
                const r = await axios.post("/studyCourseUser/recordProcess", {
                    courseId: cid, chapterId: s.chapterId, subsectionId: s.id,
                    studyTime: parseInt(s.studyFiles.videoTime) || 60, state: "2"
                });
                const ok = r?.data?.returnData == 1 || r?.returnData == 1;
                console.log(`   ↳ 尝试#${n}: ${ok ? '✅ 成功' : '⚠️ 失败(服务端未确认)'}`);
                if (ok) break;
            } catch (e) { console.log(`   ↳ 尝试#${n}: ❌ 请求异常`, e); }
            await new Promise(r => setTimeout(r, 2000));
        }
    }
    console.log("🎉 全部完成，刷新页面...");
    location.reload();
})();
